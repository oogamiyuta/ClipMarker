Imports System.Text.Json.Serialization

''' <summary>メモ1件。経過時刻は配信開始からの秒数で持つ。</summary>
Public Partial Class MarkerEntry
    Public Property Id As String = Guid.NewGuid().ToString("N")
    Public Property ElapsedSeconds As Double
    Public Property Title As String = ""
    Public Property Comment As String = ""
    ''' <summary>カテゴリ別ホットキーで付けた分類(笑い/神回など)。空なら未分類。</summary>
    Public Property Category As String = ""
    ''' <summary>このメモの時刻基準(手動/OBS録画/OBS配信)。混在しても書き出しで誤表示しない。</summary>
    Public Property TimeBase As String = ""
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

    ''' <summary>外部(OBS等)の経過時間へ時計を合わせる。合わせた後も手動時計として進み続けるので、連携が切れても止まらない。</summary>
    Public Sub SyncTo(elapsed As TimeSpan, now As DateTime)
        _accumulated = If(elapsed < TimeSpan.Zero, TimeSpan.Zero, elapsed)
        _startedAt = now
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
    ''' <summary>時刻の基準(手動/OBS録画/OBS配信)。書き出しに併記する。</summary>
    Public Property TimeBase As String = ""
    Public Property Markers As New List(Of MarkerEntry)

    Public Function Add(elapsed As TimeSpan, title As String, comment As String) As MarkerEntry
        Return Add(elapsed, title, comment, "")
    End Function

    Public Function Add(elapsed As TimeSpan, title As String, comment As String,
                        category As String,
                        Optional markerTimeBase As String = "") As MarkerEntry
        Dim entry As New MarkerEntry With {
            .ElapsedSeconds = Math.Max(0.0, elapsed.TotalSeconds),
            .Title = If(title, "").Trim(),
            .Comment = If(comment, "").Trim(),
            .Category = If(category, "").Trim(),
            .TimeBase = If(String.IsNullOrWhiteSpace(markerTimeBase),
                           If(TimeBase, ""), markerTimeBase.Trim())}
        Markers.Add(entry)
        Return entry
    End Function

    ''' <summary>直前に登録したメモを取り消す。無ければ Nothing。</summary>
    Public Function RemoveLast() As MarkerEntry
        If Markers Is Nothing OrElse Markers.Count = 0 Then Return Nothing
        Dim target = Markers(0)
        For Each marker In Markers
            If marker.CreatedAt >= target.CreatedAt Then target = marker
        Next
        Markers.Remove(target)
        Return target
    End Function

    Public Function Remove(id As String) As Boolean
        Dim target = Markers.FirstOrDefault(Function(m) m.Id = id)
        If target Is Nothing Then Return False
        Return Markers.Remove(target)
    End Function

    ''' <summary>書き出し見出し用の基準表示。全件同じならその値、混在なら混在と示す。</summary>
    Public Function TimeBaseSummary() As String
        Dim bases = Markers.Select(
            Function(m) If(String.IsNullOrWhiteSpace(m.TimeBase),
                           If(TimeBase, ""), m.TimeBase.Trim())).
            Where(Function(b) Not String.IsNullOrWhiteSpace(b)).
            Distinct().ToList()
        If bases.Count = 0 Then Return If(TimeBase, "")
        If bases.Count = 1 Then Return bases(0)
        Return $"混在({String.Join("/", bases)})"
    End Function

    Public Function Sorted() As List(Of MarkerEntry)
        Return Markers.OrderBy(Function(m) m.ElapsedSeconds).
                       ThenBy(Function(m) m.CreatedAt).ToList()
    End Function
End Class

''' <summary>カテゴリ別ホットキー1件分の設定。ワンプッシュで分類付きメモを残す。</summary>
Public Class CategoryHotkeySetting
    Public Property Name As String = ""
    Public Property Modifiers As Integer = HotkeyMod.Control Or HotkeyMod.Shift
    Public Property Key As Integer

    Public Function Clone() As CategoryHotkeySetting
        Return New CategoryHotkeySetting With {
            .Name = Name, .Modifiers = Modifiers, .Key = Key}
    End Function
End Class

Public Module CategoryHotkeyHelper

    ''' <summary>既定のカテゴリ: Ctrl+Shift+1〜4。</summary>
    Public Function Defaults() As List(Of CategoryHotkeySetting)
        Dim mods = HotkeyMod.Control Or HotkeyMod.Shift
        Return New List(Of CategoryHotkeySetting) From {
            New CategoryHotkeySetting With {.Name = "笑い", .Modifiers = mods, .Key = &H31},
            New CategoryHotkeySetting With {.Name = "神回", .Modifiers = mods, .Key = &H32},
            New CategoryHotkeySetting With {.Name = "ミス", .Modifiers = mods, .Key = &H33},
            New CategoryHotkeySetting With {.Name = "重要", .Modifiers = mods, .Key = &H34}}
    End Function

    ''' <summary>空・不正・重複を除いた有効な一覧。設定が空なら既定を返す。</summary>
    Public Function Normalize(settings As IEnumerable(Of CategoryHotkeySetting)) As List(Of CategoryHotkeySetting)
        Dim result As New List(Of CategoryHotkeySetting)
        If settings IsNot Nothing Then
            For Each item In settings
                If item Is Nothing OrElse String.IsNullOrWhiteSpace(item.Name) Then Continue For
                If item.Key <= 0 Then Continue For
                If result.Any(Function(r) r.Modifiers = item.Modifiers AndAlso r.Key = item.Key) Then Continue For
                result.Add(New CategoryHotkeySetting With {
                    .Name = item.Name.Trim(), .Modifiers = item.Modifiers, .Key = item.Key})
            Next
        End If
        If result.Count = 0 Then Return Defaults()
        Return result
    End Function

    Public Function DescribeAll(settings As IEnumerable(Of CategoryHotkeySetting)) As String
        Return String.Join(" / ", Normalize(settings).Select(
            Function(c) $"{HotkeyText.Describe(c.Modifiers, c.Key)}={c.Name}"))
    End Function

End Module

''' <summary>押した時刻より前を指す遡り補正。面白い場面に気付いて押すまでの遅れを引く。</summary>
Public Module TimeCorrection

    Public Const MaxRetrospectiveSeconds As Double = 600.0

    Public Function ClampRetrospective(seconds As Double) As Double
        If Double.IsNaN(seconds) OrElse seconds < 0 Then Return 0.0
        Return Math.Min(seconds, MaxRetrospectiveSeconds)
    End Function

    Public Function Apply(elapsed As TimeSpan, retrospectiveSeconds As Double) As TimeSpan
        Dim corrected = elapsed - TimeSpan.FromSeconds(ClampRetrospective(retrospectiveSeconds))
        Return If(corrected < TimeSpan.Zero, TimeSpan.Zero, corrected)
    End Function

End Module

''' <summary>登録確認トーストの文面。</summary>
Public Module MarkerToastText

    Public Function Format(entry As MarkerEntry, source As String) As String
        Dim category = If(String.IsNullOrWhiteSpace(entry.Category), "",
                          $"[{entry.Category.Trim()}] ")
        Dim baseNote = If(String.IsNullOrWhiteSpace(source), "", $" ({source}基準)")
        Return $"メモしました {TimeFormat.FormatElapsed(entry.Elapsed)} {category}{entry.DisplayTitle(1)}{baseNote}"
    End Function

End Module
