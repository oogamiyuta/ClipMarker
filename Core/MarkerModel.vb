Imports System.Text.Json.Serialization

''' <summary>メモ1件。経過時刻は配信開始からの秒数で持つ。</summary>
Public Partial Class MarkerEntry
    Public Property Id As String = Guid.NewGuid().ToString("N")
    Public Property ElapsedSeconds As Double
    Public Property Title As String = ""
    Public Property Comment As String = ""
    Public Property CreatedAt As DateTime = DateTime.Now

    <JsonIgnore>
    Public ReadOnly Property Elapsed As TimeSpan
        Get
            Return TimeSpan.FromSeconds(Math.Max(0.0, ElapsedSeconds))
        End Get
    End Property

    ''' <summary>表示用タイトル。空ならコメント、それも空なら仮名。</summary>
    Public Function DisplayTitle(fallbackIndex As Integer) As String
        If Not String.IsNullOrWhiteSpace(Title) Then Return Title.Trim()
        If Not String.IsNullOrWhiteSpace(Comment) Then Return Comment.Trim()
        Return $"マーカー{fallbackIndex}"
    End Function
End Class

Public Module HotkeyMod
    Public Const Alt As Integer = &H1
    Public Const Control As Integer = &H2
    Public Const Shift As Integer = &H4
    Public Const Win As Integer = &H8
    Public Const NoRepeat As Integer = &H4000
End Module

''' <summary>配信の経過時計。一時停止に対応し、時刻を注入して検証できる。</summary>
Public Class StreamClock
    Private _startedAt As DateTime?
    Private _accumulated As TimeSpan = TimeSpan.Zero

    Public ReadOnly Property IsRunning As Boolean
        Get
            Return _startedAt.HasValue
        End Get
    End Property

    Public Sub Start(now As DateTime)
        _accumulated = TimeSpan.Zero
        _startedAt = now
    End Sub

    Public Sub Pause(now As DateTime)
        If _startedAt.HasValue Then
            _accumulated += now - _startedAt.Value
            _startedAt = Nothing
        End If
    End Sub

    Public Sub [Resume](now As DateTime)
        If Not _startedAt.HasValue Then _startedAt = now
    End Sub

    Public Sub Reset()
        _startedAt = Nothing
        _accumulated = TimeSpan.Zero
    End Sub

    Public Function Elapsed(now As DateTime) As TimeSpan
        Dim total = _accumulated
        If _startedAt.HasValue Then total += now - _startedAt.Value
        If total < TimeSpan.Zero Then total = TimeSpan.Zero
        Return total
    End Function
End Class

''' <summary>メモの集まり。経過時刻順に並べて返す。</summary>
Public Partial Class MarkerBook
    Public Property StreamTitle As String = ""
    Public Property Markers As New List(Of MarkerEntry)

    Public Function Add(elapsed As TimeSpan, title As String, comment As String) As MarkerEntry
        Dim entry As New MarkerEntry With {
            .ElapsedSeconds = Math.Max(0.0, elapsed.TotalSeconds),
            .Title = If(title, "").Trim(),
            .Comment = If(comment, "").Trim()}
        Markers.Add(entry)
        Return entry
    End Function

    Public Function Remove(id As String) As Boolean
        Dim target = Markers.FirstOrDefault(Function(m) m.Id = id)
        If target Is Nothing Then Return False
        Return Markers.Remove(target)
    End Function

    Public Function Sorted() As List(Of MarkerEntry)
        Return Markers.OrderBy(Function(m) m.ElapsedSeconds).
                       ThenBy(Function(m) m.CreatedAt).ToList()
    End Function
End Class
