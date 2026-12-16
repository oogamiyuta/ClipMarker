Imports System.Net.WebSockets
Imports System.Security.Cryptography
Imports System.Text
Imports System.Text.Json
Imports System.Threading

''' <summary>
''' OBS Studio(obs-websocket v5)連携の共通部。
''' 録画/配信の経過時間(outputDuration)を基準時刻として使うための土台で、
''' 未接続・未開始のときは呼び出し側が手動時計へフォールバックする。
''' 実OBSが無くても落ちないよう、接続失敗は例外ではなく結果で返す。
''' </summary>
Public Class ObsStatus
    Public Property RecordActive As Boolean
    Public Property RecordDuration As TimeSpan?
    Public Property StreamActive As Boolean
    Public Property StreamDuration As TimeSpan?
End Class

''' <summary>OBSから受け取った経過時間を保持し、受信後の経過を足して現在値を推定する。</summary>
Public Class ObsTimeSync
    ''' <summary>これより古い受信値は使わない(接続断で古い時刻を刻まないため)。</summary>
    Public Const MaxStaleSeconds As Double = 10.0

    Private _status As ObsStatus
    Private _receivedAt As DateTime

    Public ReadOnly Property HasStatus As Boolean
        Get
            Return _status IsNot Nothing
        End Get
    End Property

    Public Sub Update(status As ObsStatus, receivedAt As DateTime)
        _status = status
        _receivedAt = receivedAt
    End Sub

    Public Sub Clear()
        _status = Nothing
    End Sub

    ''' <summary>
    ''' 現在のOBS基準経過時間。録画優先(preferRecord=True)か配信優先かを選べる。
    ''' どちらも開始していない/受信が古い場合は False(手動基準へフォールバック)。
    ''' </summary>
    Public Function TryGetElapsed(now As DateTime, preferRecord As Boolean,
                                  ByRef elapsed As TimeSpan, ByRef source As String) As Boolean
        elapsed = TimeSpan.Zero
        source = ""
        If _status Is Nothing Then Return False
        If (now - _receivedAt).TotalSeconds > MaxStaleSeconds Then Return False
        Dim drift = now - _receivedAt
        If drift < TimeSpan.Zero Then drift = TimeSpan.Zero

        Dim firstActive = If(preferRecord, _status.RecordActive, _status.StreamActive)
        Dim firstDuration = If(preferRecord, _status.RecordDuration, _status.StreamDuration)
        Dim secondActive = If(preferRecord, _status.StreamActive, _status.RecordActive)
        Dim secondDuration = If(preferRecord, _status.StreamDuration, _status.RecordDuration)

        If firstActive AndAlso firstDuration.HasValue Then
            elapsed = firstDuration.Value + drift
            source = If(preferRecord, "OBS録画", "OBS配信")
            Return True
        End If
        If secondActive AndAlso secondDuration.HasValue Then
            elapsed = secondDuration.Value + drift
            source = If(preferRecord, "OBS配信", "OBS録画")
            Return True
        End If
        Return False
    End Function
End Class

''' <summary>obs-websocket v5 の認証文字列と応答解析(純粋ロジック、selftest対象)。</summary>
Public Module ObsProtocol

    ''' <summary>Identify用認証: Base64(SHA256(Base64(SHA256(password+salt))+challenge))。</summary>
    Public Function ComputeAuthentication(password As String, salt As String,
                                          challenge As String) As String
        Dim secret = Base64Sha256(If(password, "") & If(salt, ""))
        Return Base64Sha256(secret & If(challenge, ""))
    End Function

    Private Function Base64Sha256(text As String) As String
        Using sha = SHA256.Create()
            Return Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(text)))
        End Using
    End Function

    ''' <summary>GetRecordStatus/GetStreamStatus の responseData を読む。</summary>
    Public Function ParseOutputStatus(data As JsonElement,
                                      ByRef active As Boolean,
                                      ByRef duration As TimeSpan?) As Boolean
        active = False
        duration = Nothing
        If data.ValueKind <> JsonValueKind.Object Then Return False
        Dim activeEl As JsonElement
        If data.TryGetProperty("outputActive", activeEl) AndAlso
           (activeEl.ValueKind = JsonValueKind.True OrElse
            activeEl.ValueKind = JsonValueKind.False) Then
            active = activeEl.GetBoolean()
        End If
        Dim durationEl As JsonElement
        If data.TryGetProperty("outputDuration", durationEl) AndAlso
           durationEl.ValueKind = JsonValueKind.Number Then
            Dim ms As Double
            If durationEl.TryGetDouble(ms) AndAlso ms >= 0 Then
                duration = TimeSpan.FromMilliseconds(ms)
            End If
        End If
        Return True
    End Function

    Public Function IsValidEndpoint(host As String, port As Integer) As Boolean
        If String.IsNullOrWhiteSpace(host) Then Return False
        If host.Trim().Contains(" "c) OrElse host.Trim().Contains("/"c) Then Return False
        Return port >= 1 AndAlso port <= 65535
    End Function

End Module

''' <summary>
''' obs-websocket v5 クライアント。接続して録画/配信状態を問い合わせるだけの最小実装。
''' 失敗しても例外を投げず、ErrorMessage に理由を残して False/Nothing を返す。
''' </summary>
Public Class ObsWebSocketClient
    Implements IDisposable

    Private _socket As ClientWebSocket
    Private _requestSeq As Integer = 0

    Public Property ErrorMessage As String = ""

    Public ReadOnly Property IsConnected As Boolean
        Get
            Return _socket IsNot Nothing AndAlso _socket.State = WebSocketState.Open
        End Get
    End Property

    Public Async Function ConnectAsync(host As String, port As Integer,
                                       password As String) As Task(Of Boolean)
        Disconnect()
        ErrorMessage = ""
        If Not ObsProtocol.IsValidEndpoint(host, port) Then
            ErrorMessage = "OBSの接続先(ホスト/ポート)が正しくありません。"
            Return False
        End If
        Try
            Using timeout As New CancellationTokenSource(TimeSpan.FromSeconds(4))
                _socket = New ClientWebSocket()
                Await _socket.ConnectAsync(
                    New Uri($"ws://{host.Trim()}:{port}"), timeout.Token)

                Dim hello = Await ReceiveJsonAsync(timeout.Token)
                If hello Is Nothing OrElse OpCode(hello.Value) <> 0 Then
                    ErrorMessage = "OBSからの挨拶(Hello)を受け取れませんでした。"
                    Disconnect()
                    Return False
                End If

                Dim identify As New Dictionary(Of String, Object) From {
                    {"rpcVersion", 1}}
                Dim helloData As JsonElement
                If hello.Value.TryGetProperty("d", helloData) Then
                    Dim authEl As JsonElement
                    If helloData.TryGetProperty("authentication", authEl) Then
                        Dim challenge = GetString(authEl, "challenge")
                        Dim salt = GetString(authEl, "salt")
                        If String.IsNullOrEmpty(password) Then
                            ErrorMessage = "OBS側でパスワードが必要です。設定に入力してください。"
                            Disconnect()
                            Return False
                        End If
                        identify("authentication") =
                            ObsProtocol.ComputeAuthentication(password, salt, challenge)
                    End If
                End If
                Await SendJsonAsync(1, identify, timeout.Token)

                Dim identified = Await ReceiveJsonAsync(timeout.Token)
                If identified Is Nothing OrElse OpCode(identified.Value) <> 2 Then
                    ErrorMessage = "OBSへの認証に失敗しました(パスワードを確認してください)。"
                    Disconnect()
                    Return False
                End If
            End Using
            Return True
        Catch ex As Exception
            ErrorMessage = $"OBSに接続できませんでした: {ex.Message}"
            Disconnect()
            Return False
        End Try
    End Function

    ''' <summary>録画と配信の状態をまとめて取る。失敗したら Nothing。</summary>
    Public Async Function GetStatusAsync() As Task(Of ObsStatus)
        If Not IsConnected Then Return Nothing
        Try
            Using timeout As New CancellationTokenSource(TimeSpan.FromSeconds(3))
                Dim status As New ObsStatus()
                Dim record = Await RequestAsync("GetRecordStatus", timeout.Token)
                If record.HasValue Then
                    Dim active As Boolean
                    Dim duration As TimeSpan?
                    If ObsProtocol.ParseOutputStatus(record.Value, active, duration) Then
                        status.RecordActive = active
                        status.RecordDuration = duration
                    End If
                End If
                Dim stream = Await RequestAsync("GetStreamStatus", timeout.Token)
                If stream.HasValue Then
                    Dim active As Boolean
                    Dim duration As TimeSpan?
                    If ObsProtocol.ParseOutputStatus(stream.Value, active, duration) Then
                        status.StreamActive = active
                        status.StreamDuration = duration
                    End If
                End If
                If Not record.HasValue AndAlso Not stream.HasValue Then Return Nothing
                Return status
            End Using
        Catch ex As Exception
            ErrorMessage = $"OBSの状態取得に失敗しました: {ex.Message}"
            Return Nothing
        End Try
    End Function

    Private Async Function RequestAsync(requestType As String,
                                        token As CancellationToken) As Task(Of JsonElement?)
        _requestSeq += 1
        Dim requestId = _requestSeq.ToString(Globalization.CultureInfo.InvariantCulture)
        Dim body As New Dictionary(Of String, Object) From {
            {"requestType", requestType}, {"requestId", requestId}}
        Await SendJsonAsync(6, body, token)
        ' イベント(op=5)などが混ざるので、自分の応答(op=7)が来るまで読む
        For i As Integer = 1 To 20
            Dim message = Await ReceiveJsonAsync(token)
            If message Is Nothing Then Return Nothing
            If OpCode(message.Value) <> 7 Then Continue For
            Dim data As JsonElement
            If Not message.Value.TryGetProperty("d", data) Then Return Nothing
            If GetString(data, "requestId") <> requestId Then Continue For
            Dim responseData As JsonElement
            If data.TryGetProperty("responseData", responseData) Then
                Return responseData.Clone()
            End If
            Return Nothing
        Next
        Return Nothing
    End Function

    Private Async Function SendJsonAsync(op As Integer, data As Object,
                                         token As CancellationToken) As Task
        Dim payload As New Dictionary(Of String, Object) From {{"op", op}, {"d", data}}
        Dim bytes = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(payload))
        Await _socket.SendAsync(New ArraySegment(Of Byte)(bytes),
                                WebSocketMessageType.Text, True, token)
    End Function

    Private Async Function ReceiveJsonAsync(token As CancellationToken) As Task(Of JsonElement?)
        Dim buffer(8191) As Byte
        Using stream As New IO.MemoryStream()
            Dim result As WebSocketReceiveResult
            Do
                result = Await _socket.ReceiveAsync(
                    New ArraySegment(Of Byte)(buffer), token)
                If result.MessageType = WebSocketMessageType.Close Then Return Nothing
                stream.Write(buffer, 0, result.Count)
            Loop While Not result.EndOfMessage
            Using doc = JsonDocument.Parse(stream.ToArray())
                Return doc.RootElement.Clone()
            End Using
        End Using
    End Function

    Private Shared Function OpCode(message As JsonElement) As Integer
        Dim opEl As JsonElement
        If message.ValueKind = JsonValueKind.Object AndAlso
           message.TryGetProperty("op", opEl) AndAlso
           opEl.ValueKind = JsonValueKind.Number Then
            Dim op As Integer
            If opEl.TryGetInt32(op) Then Return op
        End If
        Return -1
    End Function

    Private Shared Function GetString(element As JsonElement, name As String) As String
        Dim value As JsonElement
        If element.ValueKind = JsonValueKind.Object AndAlso
           element.TryGetProperty(name, value) AndAlso
           value.ValueKind = JsonValueKind.String Then
            Return If(value.GetString(), "")
        End If
        Return ""
    End Function

    Public Sub Disconnect()
        If _socket IsNot Nothing Then
            Try
                _socket.Abort()
            Catch
            End Try
            _socket.Dispose()
            _socket = Nothing
        End If
    End Sub

    Public Sub Dispose() Implements IDisposable.Dispose
        Disconnect()
    End Sub

End Class
