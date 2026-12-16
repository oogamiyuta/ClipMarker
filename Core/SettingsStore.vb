Imports System.IO
Imports System.Text
Imports System.Text.Json

''' <summary>
''' アプリ設定。無料版はホットキー設定のみを持つ。
''' 有料版はこの型を部分クラスで拡張し、配信プロファイルなどを同じ
''' settings.json に保存する(無料版で読み込んでも未知の項目は無視される)。
''' </summary>
Public Partial Class AppSettings
    ''' <summary>RegisterHotKeyの修飾キー(MOD_ALT=1, MOD_CONTROL=2, MOD_SHIFT=4, MOD_WIN=8)。</summary>
    Public Property HotkeyModifiers As Integer = HotkeyMod.Control Or HotkeyMod.Shift
    ''' <summary>仮想キーコード。既定は M (0x4D)。</summary>
    Public Property HotkeyKey As Integer = &H4D
    ''' <summary>カテゴリ別ホットキー(既定 Ctrl+Shift+1〜4)。</summary>
    Public Property CategoryHotkeys As List(Of CategoryHotkeySetting) = CategoryHotkeyHelper.Defaults()
    ''' <summary>直前マーカー取消ホットキーの修飾キー。既定 Ctrl+Shift。</summary>
    Public Property UndoHotkeyModifiers As Integer = HotkeyMod.Control Or HotkeyMod.Shift
    ''' <summary>直前マーカー取消ホットキー。既定 U (0x55)。</summary>
    Public Property UndoHotkeyKey As Integer = &H55
    ''' <summary>遡り補正(秒)。押した時刻からこの秒数だけ前を記録する。0で無効。</summary>
    Public Property RetrospectiveSeconds As Double = 5.0
    ''' <summary>キャプチャに映らない登録確認トーストを出すか。</summary>
    Public Property ShowToast As Boolean = True
    ''' <summary>OBS録画/配信の経過時間を基準にするか(未接続時は手動基準)。</summary>
    Public Property UseObsTimeBase As Boolean = False
    Public Property ObsHost As String = "127.0.0.1"
    Public Property ObsPort As Integer = 4455
    ''' <summary>obs-websocketのパスワード(平文保存。他人と共有しないこと)。</summary>
    Public Property ObsPassword As String = ""
End Class

''' <summary>設定とメモ自動保存の読み書き。</summary>
Public Module SettingsStore

    Private ReadOnly JsonOptions As New JsonSerializerOptions With {
        .WriteIndented = True,
        .Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping}

    Public Function SettingsDirectory() As String
        Return Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ClipMarker")
    End Function

    Public Function DefaultSettingsPath() As String
        Return Path.Combine(SettingsDirectory(), "settings.json")
    End Function

    Public Function DefaultAutosavePath() As String
        Return Path.Combine(SettingsDirectory(), "session-autosave.json")
    End Function

    Public Function LoadSettings(path As String) As AppSettings
        Try
            If File.Exists(path) Then
                Dim loaded = JsonSerializer.Deserialize(Of AppSettings)(
                    File.ReadAllText(path, Encoding.UTF8), JsonOptions)
                If loaded IsNot Nothing Then Return loaded
            End If
        Catch
            ' 壊れた設定は既定に戻す
        End Try
        Return New AppSettings()
    End Function

    Public Sub SaveSettings(path As String, settings As AppSettings)
        SaveJson(path, settings)
    End Sub

    Public Sub SaveSession(path As String, book As MarkerBook)
        SaveJson(path, book)
    End Sub

    Public Function LoadSession(path As String) As MarkerBook
        Try
            If File.Exists(path) Then
                Dim loaded = JsonSerializer.Deserialize(Of MarkerBook)(
                    File.ReadAllText(path, Encoding.UTF8), JsonOptions)
                If loaded IsNot Nothing AndAlso loaded.Markers IsNot Nothing Then Return loaded
            End If
        Catch
        End Try
        Return Nothing
    End Function

    Private Sub SaveJson(Of T)(path As String, value As T)
        Dim dir = IO.Path.GetDirectoryName(IO.Path.GetFullPath(path))
        If Not String.IsNullOrEmpty(dir) Then Directory.CreateDirectory(dir)
        File.WriteAllText(path, JsonSerializer.Serialize(value, JsonOptions),
                          New UTF8Encoding(encoderShouldEmitUTF8Identifier:=False))
    End Sub

End Module
