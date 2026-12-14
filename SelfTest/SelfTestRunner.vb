Imports System.IO
Imports System.Text

''' <summary>
''' 自動検証(無料版)。経過時刻の整形、時計、CSV/テキスト書き出し、
''' 版の出し分け、設定とメモ自動保存の往復を確認する。
''' </summary>
Public Module SelfTestRunner

    Private _passed As Integer
    Private _failed As Integer
    Private ReadOnly _log As New StringBuilder()

    Public Function Run(outputDir As String) As Integer
        _passed = 0
        _failed = 0
        _log.Clear()
        Directory.CreateDirectory(outputDir)

        TestTimeFormat()
        TestClock()
        TestMarkerBook()
        TestExport(outputDir)
        TestEditionGates()
        TestSettings(outputDir)

        Dim summary = $"selftest: {_passed} passed, {_failed} failed"
        _log.AppendLine(summary)
        Console.WriteLine(_log.ToString())
        File.WriteAllText(Path.Combine(outputDir, "selftest-report.txt"),
                          _log.ToString(), New UTF8Encoding(False))
        Return If(_failed = 0, 0, 1)
    End Function

    Private Sub Check(name As String, condition As Boolean, Optional detail As String = "")
        If condition Then
            _passed += 1
            _log.AppendLine($"PASS {name}")
        Else
            _failed += 1
            _log.AppendLine($"FAIL {name} {detail}")
        End If
    End Sub

    Private Sub CheckEqual(name As String, expected As String, actual As String)
        Check(name, String.Equals(expected, actual, StringComparison.Ordinal),
              $"(expected=[{expected}] actual=[{actual}])")
    End Sub

    Private Sub TestTimeFormat()
        CheckEqual("time 0秒", "0:00", TimeFormat.FormatElapsed(TimeSpan.Zero))
        CheckEqual("time 9秒", "0:09", TimeFormat.FormatElapsed(TimeSpan.FromSeconds(9)))
        CheckEqual("time 65秒", "1:05", TimeFormat.FormatElapsed(TimeSpan.FromSeconds(65)))
        CheckEqual("time 59分59秒", "59:59", TimeFormat.FormatElapsed(TimeSpan.FromSeconds(3599)))
        CheckEqual("time ちょうど1時間", "1:00:00", TimeFormat.FormatElapsed(TimeSpan.FromSeconds(3600)))
        CheckEqual("time 1時間1分1秒", "1:01:01", TimeFormat.FormatElapsed(TimeSpan.FromSeconds(3661)))
        CheckEqual("time 10時間", "10:00:00", TimeFormat.FormatElapsed(TimeSpan.FromSeconds(36000)))
        CheckEqual("time 小数秒切り捨て", "0:09", TimeFormat.FormatElapsed(TimeSpan.FromSeconds(9.9)))
        CheckEqual("time 負数は0扱い", "0:00", TimeFormat.FormatElapsed(TimeSpan.FromSeconds(-5)))
        CheckEqual("hms 常時3桁", "0:01:05", TimeFormat.FormatHms(TimeSpan.FromSeconds(65)))

        Check("parse m:ss", TimeFormat.ParseElapsed("1:05").Equals(TimeSpan.FromSeconds(65)))
        Check("parse h:mm:ss", TimeFormat.ParseElapsed("1:01:01").Equals(TimeSpan.FromSeconds(3661)))
        Check("parse 秒のみ", TimeFormat.ParseElapsed("90").Equals(TimeSpan.FromSeconds(90)))
        Check("parse 60秒以上は不正", TimeFormat.ParseElapsed("1:60") Is Nothing)
        Check("parse 空は不正", TimeFormat.ParseElapsed("") Is Nothing)
        Check("parse 文字は不正", TimeFormat.ParseElapsed("abc") Is Nothing)
        Dim roundTrip = TimeFormat.ParseElapsed(TimeFormat.FormatElapsed(TimeSpan.FromSeconds(3723)))
        Check("parse 整形と往復", roundTrip.HasValue AndAlso roundTrip.Value = TimeSpan.FromSeconds(3723))
    End Sub

    Private Sub TestClock()
        Dim t0 As New DateTime(2026, 12, 14, 20, 0, 0)
        Dim clock As New StreamClock()
        Check("clock 開始前は0", clock.Elapsed(t0) = TimeSpan.Zero)
        clock.Start(t0)
        Check("clock 90秒経過", clock.Elapsed(t0.AddSeconds(90)) = TimeSpan.FromSeconds(90))
        clock.Pause(t0.AddSeconds(90))
        Check("clock 一時停止中は進まない", clock.Elapsed(t0.AddSeconds(600)) = TimeSpan.FromSeconds(90))
        clock.Resume(t0.AddSeconds(600))
        Check("clock 再開後は続きから", clock.Elapsed(t0.AddSeconds(630)) = TimeSpan.FromSeconds(120))
        clock.Reset()
        Check("clock リセットで0", clock.Elapsed(t0.AddSeconds(999)) = TimeSpan.Zero)
    End Sub

    Private Function SampleBook() As MarkerBook
        Dim book As New MarkerBook With {.StreamTitle = "テスト配信"}
        book.Add(TimeSpan.FromSeconds(3723), "神回シーン", "笑いすぎた")
        book.Add(TimeSpan.FromSeconds(65), "序盤の見どころ", "")
        book.Add(TimeSpan.FromSeconds(600), "", "コメントだけ")
        Return book
    End Function

    Private Sub TestMarkerBook()
        Dim book = SampleBook()
        Dim sorted = book.Sorted()
        Check("book 経過順に並ぶ", sorted(0).ElapsedSeconds = 65 AndAlso
              sorted(1).ElapsedSeconds = 600 AndAlso sorted(2).ElapsedSeconds = 3723)
        CheckEqual("book タイトル優先", "神回シーン", sorted(2).DisplayTitle(3))
        CheckEqual("book 空タイトルはコメント", "コメントだけ", sorted(1).DisplayTitle(2))
        Dim blank As New MarkerEntry()
        CheckEqual("book 両方空なら仮名", "マーカー4", blank.DisplayTitle(4))
        Check("book 削除できる", book.Remove(sorted(0).Id) AndAlso book.Markers.Count = 2)
        Check("book 無いIDは削除失敗", Not book.Remove("no-such-id"))
    End Sub

    Private Sub TestExport(outputDir As String)
        Dim book = SampleBook()
        Dim text = ExportService.ToText(book)
        Check("text 配信タイトル入り", text.StartsWith("テスト配信"))
        Check("text 経過順と表記", text.Contains("1:05 序盤の見どころ"))
        Check("text コメント併記", text.Contains("1:02:03 神回シーン - 笑いすぎた"))

        Dim tricky As New MarkerBook()
        tricky.Add(TimeSpan.FromSeconds(30), "カンマ,入り", "引用""符""入り")
        Dim csv = ExportService.ToCsv(tricky)
        Check("csv ヘッダー", csv.StartsWith("経過時間,秒,タイトル,コメント"))
        Check("csv カンマは引用", csv.Contains("""カンマ,入り"""), csv)
        Check("csv 引用符は二重化", csv.Contains("""引用""""符""""入り"""), csv)
        CheckEqual("csv 通常文字列はそのまま", "abc", ExportService.EscapeCsvField("abc"))

        Dim csvPath = Path.Combine(outputDir, "sample-markers.csv")
        ExportService.SaveUtf8Bom(csvPath, ExportService.ToCsv(book))
        Dim bytes = File.ReadAllBytes(csvPath)
        Check("csv UTF-8 BOM付き", bytes.Length > 3 AndAlso
              bytes(0) = &HEF AndAlso bytes(1) = &HBB AndAlso bytes(2) = &HBF)
        ExportService.SaveUtf8Bom(Path.Combine(outputDir, "sample-markers.txt"), text)
    End Sub

    Private Sub TestEditionGates()
        Check("edition 無料版である", EditionGate.Current = Edition.Free AndAlso Not EditionGate.IsPro)
        CheckEqual("edition 表示名", "無料版", EditionGate.DisplayName)
        Check("edition 無料版は記録可", EditionGate.CanRecordHotkey)
        Check("edition 無料版は書き出し可",
              EditionGate.CanExportText AndAlso EditionGate.CanExportCsv)
        Check("edition 無料版はチャプター不可", Not EditionGate.CanUseChapterFormat)
        Check("edition 無料版はDiscord不可", Not EditionGate.CanUseDiscordShare)
        Check("edition 無料版はプロファイル不可", Not EditionGate.CanUseProfiles)
        Check("edition 無料版はタグ不可", Not EditionGate.CanUseTags)
    End Sub

    Private Sub TestSettings(outputDir As String)
        Dim settings As New AppSettings With {
            .HotkeyModifiers = HotkeyMod.Control Or HotkeyMod.Alt,
            .HotkeyKey = &H47} ' G
        Dim settingsPath = Path.Combine(outputDir, "test-settings.json")
        SettingsStore.SaveSettings(settingsPath, settings)
        Dim loaded = SettingsStore.LoadSettings(settingsPath)
        Check("settings 保存と読み込み", loaded.HotkeyKey = &H47 AndAlso
              loaded.HotkeyModifiers = (HotkeyMod.Control Or HotkeyMod.Alt))
        CheckEqual("settings ホットキー表示", "Ctrl+Alt+G",
                   HotkeyText.Describe(loaded.HotkeyModifiers, loaded.HotkeyKey))
        CheckEqual("settings 既定ホットキー表示", "Ctrl+Shift+M",
                   HotkeyText.Describe(New AppSettings().HotkeyModifiers,
                                       New AppSettings().HotkeyKey))

        Dim missing = SettingsStore.LoadSettings(Path.Combine(outputDir, "no-such.json"))
        Check("settings 無ければ既定", missing.HotkeyKey = &H4D)

        Dim book = SampleBook()
        Dim sessionPath = Path.Combine(outputDir, "test-session.json")
        SettingsStore.SaveSession(sessionPath, book)
        Dim restored = SettingsStore.LoadSession(sessionPath)
        Check("session 自動保存の復元", restored IsNot Nothing AndAlso
              restored.Markers.Count = 3 AndAlso restored.StreamTitle = "テスト配信")
        Check("session 無ければNothing",
              SettingsStore.LoadSession(Path.Combine(outputDir, "no-session.json")) Is Nothing)
    End Sub

End Module
