Imports System.Globalization
Imports System.IO
Imports System.Text

''' <summary>テキスト/CSV書き出し(無料版)。Excelで開けるようUTF-8 BOM付きで保存する。</summary>
Public Module ExportService

    Public Function ToText(book As MarkerBook) As String
        Dim sb As New StringBuilder()
        If Not String.IsNullOrWhiteSpace(book.StreamTitle) Then
            sb.AppendLine(book.StreamTitle.Trim())
            sb.AppendLine()
        End If
        Dim index As Integer = 0
        For Each marker In book.Sorted()
            index += 1
            Dim line = $"{TimeFormat.FormatElapsed(marker.Elapsed)} {marker.DisplayTitle(index)}"
            If Not String.IsNullOrWhiteSpace(marker.Comment) AndAlso
               Not String.Equals(marker.Comment.Trim(), marker.DisplayTitle(index), StringComparison.Ordinal) Then
                line &= $" - {marker.Comment.Trim()}"
            End If
            sb.AppendLine(line)
        Next
        Return sb.ToString().TrimEnd()
    End Function

    Public Function ToCsv(book As MarkerBook) As String
        Dim sb As New StringBuilder()
        sb.AppendLine("経過時間,秒,タイトル,コメント")
        Dim index As Integer = 0
        For Each marker In book.Sorted()
            index += 1
            Dim fields = {
                TimeFormat.FormatElapsed(marker.Elapsed),
                Math.Floor(marker.ElapsedSeconds).ToString(CultureInfo.InvariantCulture),
                marker.DisplayTitle(index),
                If(marker.Comment, "")}
            sb.AppendLine(String.Join(",", fields.Select(Function(f) EscapeCsvField(f))))
        Next
        Return sb.ToString().TrimEnd()
    End Function

    Public Function EscapeCsvField(field As String) As String
        If field Is Nothing Then Return ""
        If field.Contains(","c) OrElse field.Contains(""""c) OrElse
           field.Contains(vbLf) OrElse field.Contains(vbCr) Then
            Return """" & field.Replace("""", """""") & """"
        End If
        Return field
    End Function

    Public Sub SaveUtf8Bom(path As String, content As String)
        Dim dir = IO.Path.GetDirectoryName(IO.Path.GetFullPath(path))
        If Not String.IsNullOrEmpty(dir) Then Directory.CreateDirectory(dir)
        File.WriteAllText(path, content, New UTF8Encoding(encoderShouldEmitUTF8Identifier:=True))
    End Sub

End Module
