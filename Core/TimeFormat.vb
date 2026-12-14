Imports System.Globalization

''' <summary>経過時刻の整形と解析。YouTubeチャプター形式(0:00 / 1:02:03)に合わせる。</summary>
Public Module TimeFormat

    ''' <summary>1時間未満は m:ss、1時間以上は h:mm:ss。小数秒は切り捨て。</summary>
    Public Function FormatElapsed(elapsed As TimeSpan) As String
        Dim totalSeconds As Long = CLng(Math.Floor(Math.Max(0.0, elapsed.TotalSeconds)))
        Dim h As Long = totalSeconds \ 3600
        Dim m As Long = (totalSeconds Mod 3600) \ 60
        Dim s As Long = totalSeconds Mod 60
        If h > 0 Then
            Return String.Format(CultureInfo.InvariantCulture, "{0}:{1:00}:{2:00}", h, m, s)
        End If
        Return String.Format(CultureInfo.InvariantCulture, "{0}:{1:00}", m, s)
    End Function

    ''' <summary>一覧表示用に常時 h:mm:ss。</summary>
    Public Function FormatHms(elapsed As TimeSpan) As String
        Dim totalSeconds As Long = CLng(Math.Floor(Math.Max(0.0, elapsed.TotalSeconds)))
        Dim h As Long = totalSeconds \ 3600
        Dim m As Long = (totalSeconds Mod 3600) \ 60
        Dim s As Long = totalSeconds Mod 60
        Return String.Format(CultureInfo.InvariantCulture, "{0}:{1:00}:{2:00}", h, m, s)
    End Function

    ''' <summary>"m:ss" / "h:mm:ss" / 秒数だけの文字列を解析する。失敗したら Nothing。</summary>
    Public Function ParseElapsed(text As String) As TimeSpan?
        If String.IsNullOrWhiteSpace(text) Then Return Nothing
        Dim parts = text.Trim().Split(":"c)
        Try
            If parts.Length = 1 Then
                Dim sec As Double
                If Double.TryParse(parts(0), NumberStyles.Float, CultureInfo.InvariantCulture, sec) AndAlso sec >= 0 Then
                    Return TimeSpan.FromSeconds(sec)
                End If
                Return Nothing
            ElseIf parts.Length = 2 OrElse parts.Length = 3 Then
                Dim nums As New List(Of Long)
                For Each p In parts
                    Dim v As Long
                    If Not Long.TryParse(p.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, v) OrElse v < 0 Then
                        Return Nothing
                    End If
                    nums.Add(v)
                Next
                If parts.Length = 2 Then
                    If nums(1) >= 60 Then Return Nothing
                    Return New TimeSpan(0, CInt(nums(0)), CInt(nums(1)))
                End If
                If nums(1) >= 60 OrElse nums(2) >= 60 Then Return Nothing
                Return New TimeSpan(CInt(nums(0)), CInt(nums(1)), CInt(nums(2)))
            End If
        Catch ex As OverflowException
            Return Nothing
        End Try
        Return Nothing
    End Function

End Module
