Imports System.IO
Imports System.Text
Imports System.Text.Json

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
        TestCategoryUndoRetrospective()
        TestObsMock(outputDir)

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
        Check("csv ヘッダー", csv.StartsWith("経過時間,秒,タイトル,コメント,カテゴリ,基準"))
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
        Check("edition 無料版はカテゴリ可", EditionGate.CanUseCategoryHotkeys)
        Check("edition 無料版はOBS基準可", EditionGate.CanUseObsTimeBase)
        Check("edition 無料版は編集出力不可", Not EditionGate.CanUseEditorExport)
        Check("edition 無料版は重要度不可", Not EditionGate.CanUseImportanceHotkeys)
        Check("edition 無料版はOBS自動同期不可", Not EditionGate.CanUseObsAutoSync)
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

        ' 旧形式(ホットキーだけ)の設定でも新項目は既定で読める
        Dim legacyPath = Path.Combine(outputDir, "legacy-settings.json")
        File.WriteAllText(legacyPath,
                          "{""HotkeyModifiers"": 6, ""HotkeyKey"": 77}",
                          New UTF8Encoding(False))
        Dim legacy = SettingsStore.LoadSettings(legacyPath)
        Check("settings 旧形式互換", legacy.HotkeyKey = &H4D AndAlso
              legacy.RetrospectiveSeconds = 5.0 AndAlso legacy.ShowToast AndAlso
              CategoryHotkeyHelper.Normalize(legacy.CategoryHotkeys).Count = 4 AndAlso
              legacy.ObsPort = 4455 AndAlso Not legacy.UseObsTimeBase)

        Dim featureSettings As New AppSettings With {
            .RetrospectiveSeconds = 12.5, .UseObsTimeBase = True,
            .ObsHost = "192.168.12.10", .ObsPort = 4456}
        Dim featurePath = Path.Combine(outputDir, "feature-settings.json")
        SettingsStore.SaveSettings(featurePath, featureSettings)
        Dim featureLoaded = SettingsStore.LoadSettings(featurePath)
        Check("settings 新項目の往復", featureLoaded.RetrospectiveSeconds = 12.5 AndAlso
              featureLoaded.UseObsTimeBase AndAlso featureLoaded.ObsPort = 4456 AndAlso
              featureLoaded.CategoryHotkeys.Count = 4)
    End Sub

    Private Sub TestCategoryUndoRetrospective()
        Dim defaults = CategoryHotkeyHelper.Defaults()
        Check("category 既定4件", defaults.Count = 4 AndAlso defaults(0).Name = "笑い")
        CheckEqual("category 既定表示", "Ctrl+Shift+1=笑い / Ctrl+Shift+2=神回 / Ctrl+Shift+3=ミス / Ctrl+Shift+4=重要",
                   CategoryHotkeyHelper.DescribeAll(defaults))
        Dim messy As New List(Of CategoryHotkeySetting) From {
            New CategoryHotkeySetting With {.Name = " A ", .Modifiers = 6, .Key = &H41},
            New CategoryHotkeySetting With {.Name = "重複", .Modifiers = 6, .Key = &H41},
            New CategoryHotkeySetting With {.Name = "", .Modifiers = 6, .Key = &H42},
            New CategoryHotkeySetting With {.Name = "キー無し", .Modifiers = 6, .Key = 0}}
        Dim normalized = CategoryHotkeyHelper.Normalize(messy)
        Check("category 正規化", normalized.Count = 1 AndAlso normalized(0).Name = "A")
        Check("category 空なら既定", CategoryHotkeyHelper.Normalize(Nothing).Count = 4)

        Dim book As New MarkerBook With {.TimeBase = "OBS録画"}
        Dim first = book.Add(TimeSpan.FromSeconds(100), "場面", "", "神回")
        book.Add(TimeSpan.FromSeconds(200), "次", "", "笑い")
        CheckEqual("category 保持", "神回", first.Category)
        Dim text = ExportService.ToText(book)
        Check("category テキスト併記", text.Contains("[神回] 場面"), text)
        Check("category 基準併記", text.Contains("基準: OBS録画"), text)
        Dim csv = ExportService.ToCsv(book)
        Check("category CSV併記", csv.Contains(",神回,OBS録画"), csv)

        Dim removed = book.RemoveLast()
        Check("undo 直前を取り消す", removed IsNot Nothing AndAlso
              removed.Title = "次" AndAlso book.Markers.Count = 1)
        Check("undo 空ならNothing", New MarkerBook().RemoveLast() Is Nothing)

        Check("retrospective 5秒遡る",
              TimeCorrection.Apply(TimeSpan.FromSeconds(100), 5) = TimeSpan.FromSeconds(95))
        Check("retrospective 0未満は0",
              TimeCorrection.Apply(TimeSpan.FromSeconds(3), 5) = TimeSpan.Zero)
        Check("retrospective 上限",
              TimeCorrection.ClampRetrospective(9999) = TimeCorrection.MaxRetrospectiveSeconds)
        Check("retrospective 負数は無効", TimeCorrection.ClampRetrospective(-1) = 0.0)

        Dim mixed As New MarkerBook()
        mixed.Add(TimeSpan.FromSeconds(10), "手動メモ", "", "", "手動")
        mixed.Add(TimeSpan.FromSeconds(20), "OBSメモ", "", "", "OBS録画")
        CheckEqual("timebase 混在表示", "混在(手動/OBS録画)", mixed.TimeBaseSummary())
        Dim mixedCsv = ExportService.ToCsv(mixed)
        Check("timebase CSVはメモごと", mixedCsv.Contains("手動メモ,,手動") OrElse
              mixedCsv.Contains(",手動"), mixedCsv)
        Check("timebase テキストは混在表示",
              ExportService.ToText(mixed).Contains("基準: 混在(手動/OBS録画)"))

        Dim toast = MarkerToastText.Format(first, "OBS録画")
        Check("toast 文面", toast.Contains("1:40") AndAlso toast.Contains("[神回]") AndAlso
              toast.Contains("OBS録画基準"), toast)
    End Sub

    Private Sub TestObsMock(outputDir As String)
        ' 実OBSの代わりにモック応答で解析と基準計算を検証する
        Dim recordJson = "{""outputActive"": true, ""outputDuration"": 3723000, ""outputTimecode"": ""01:02:03.000""}"
        Using doc = JsonDocument.Parse(recordJson)
            Dim active As Boolean
            Dim duration As TimeSpan?
            Check("obs 録画状態の解析",
                  ObsProtocol.ParseOutputStatus(doc.RootElement, active, duration) AndAlso
                  active AndAlso duration.HasValue AndAlso
                  duration.Value = TimeSpan.FromSeconds(3723))
        End Using
        Using doc = JsonDocument.Parse("{""outputActive"": false}")
            Dim active As Boolean
            Dim duration As TimeSpan?
            ObsProtocol.ParseOutputStatus(doc.RootElement, active, duration)
            Check("obs 未開始の解析", Not active AndAlso Not duration.HasValue)
        End Using

        Dim t0 As New DateTime(2026, 12, 16, 20, 0, 0)
        Dim sync As New ObsTimeSync()
        Dim elapsed As TimeSpan
        Dim source As String = ""
        Check("obs 未接続は手動へ", Not sync.TryGetElapsed(t0, True, elapsed, source))
        sync.Update(New ObsStatus With {
            .RecordActive = True, .RecordDuration = TimeSpan.FromSeconds(600),
            .StreamActive = True, .StreamDuration = TimeSpan.FromSeconds(900)}, t0)
        Check("obs 録画優先と経過推定",
              sync.TryGetElapsed(t0.AddSeconds(5), True, elapsed, source) AndAlso
              elapsed = TimeSpan.FromSeconds(605) AndAlso source = "OBS録画")
        Check("obs 配信優先",
              sync.TryGetElapsed(t0.AddSeconds(5), False, elapsed, source) AndAlso
              elapsed = TimeSpan.FromSeconds(905) AndAlso source = "OBS配信")
        Check("obs 古い受信は使わない",
              Not sync.TryGetElapsed(t0.AddSeconds(60), True, elapsed, source))
        sync.Update(New ObsStatus With {.RecordActive = False, .StreamActive = False}, t0)
        Check("obs 未開始は手動へ", Not sync.TryGetElapsed(t0, True, elapsed, source))

        Check("obs 認証文字列が決定的",
              ObsProtocol.ComputeAuthentication("pw", "salt", "challenge") =
              ObsProtocol.ComputeAuthentication("pw", "salt", "challenge") AndAlso
              ObsProtocol.ComputeAuthentication("pw", "salt", "challenge").Length > 20)
        Check("obs 接続先検証", ObsProtocol.IsValidEndpoint("127.0.0.1", 4455) AndAlso
              Not ObsProtocol.IsValidEndpoint("", 4455) AndAlso
              Not ObsProtocol.IsValidEndpoint("127.0.0.1", 0))

        ' OBS基準で書き出したサンプル
        Dim book As New MarkerBook With {.StreamTitle = "OBS基準サンプル", .TimeBase = "OBS録画"}
        book.Add(TimeSpan.FromSeconds(630), "神回シーン", "", "神回")
        ExportService.SaveUtf8Bom(Path.Combine(outputDir, "sample-obs-markers.txt"),
                                  ExportService.ToText(book))
    End Sub

End Module
