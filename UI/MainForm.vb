Imports System.Drawing
Imports System.IO
Imports System.Media
Imports System.Windows.Forms

''' <summary>
''' メイン画面(無料版)。配信開始で時計を回し、ホットキー(既定 Ctrl+Shift+M)で
''' 経過時刻付きメモを残す。無料版は記録とテキスト/CSV書き出しまで。
''' チャプター文の自動整形・Discord共有・配信プロファイル・タグ付けは
''' 有料版(980円)の機能で、無料版では案内表示のみ行う。
''' </summary>
Public Class MainForm
    Inherits Form

    Private Const ProGuideText As String =
        "有料版(980円、BOOTHで販売)の機能です。" & vbLf & vbLf &
        "有料版では次の機能が使えます。" & vbLf &
        "・YouTube概要欄用チャプター文の自動整形(0:00開始の自動挿入、10秒未満の間引き)" & vbLf &
        "・Discordへの共有(Webhook)" & vbLf &
        "・配信プロファイル切り替え(ホットキーと送信先を配信ごとに保持)" & vbLf &
        "・メモへのタグ付け" & vbLf & vbLf &
        "無料版ではホットキー記録とテキスト/CSV書き出しが使えます。"

    Private ReadOnly _settings As AppSettings
    Private ReadOnly _clock As New StreamClock()
    Private ReadOnly _book As New MarkerBook()
    Private ReadOnly _hotkey As New HotkeyManager()
    Private ReadOnly _timer As New Timer() With {.Interval = 250}

    Private _streamTitleBox As TextBox
    Private _elapsedLabel As Label
    Private _startButton As Button
    Private _pauseButton As Button
    Private _titleBox As TextBox
    Private _commentBox As TextBox
    Private _ctrlCheck As CheckBox
    Private _altCheck As CheckBox
    Private _shiftCheck As CheckBox
    Private _keyCombo As ComboBox
    Private _hotkeyStatus As Label
    Private _list As ListView
    Private _statusLabel As Label

    Public Sub New()
        _settings = SettingsStore.LoadSettings(SettingsStore.DefaultSettingsPath())
        BuildUi()
        ApplyHotkeyToUi()
        RegisterCurrentHotkey()
        AddHandler _hotkey.HotkeyPressed, AddressOf OnHotkeyPressed
        AddHandler _timer.Tick, AddressOf OnTimerTick
        _timer.Start()
        RefreshList()
    End Sub

    ' ---------------- UI構築 ----------------

    Private Sub BuildUi()
        Text = $"切り抜きマーカー ({EditionGate.DisplayName})"
        Size = New Size(1020, 700)
        MinimumSize = New Size(860, 580)
        StartPosition = FormStartPosition.CenterScreen
        Font = New Font("Yu Gothic UI", 9.5F)

        Dim root As New TableLayoutPanel With {
            .Dock = DockStyle.Fill, .ColumnCount = 1, .RowCount = 5, .Padding = New Padding(10)}
        root.RowStyles.Add(New RowStyle(SizeType.AutoSize))
        root.RowStyles.Add(New RowStyle(SizeType.AutoSize))
        root.RowStyles.Add(New RowStyle(SizeType.AutoSize))
        root.RowStyles.Add(New RowStyle(SizeType.Percent, 100))
        root.RowStyles.Add(New RowStyle(SizeType.AutoSize))
        Controls.Add(root)

        ' 1段目: 版表示と有料版の案内
        Dim topRow As New FlowLayoutPanel With {.Dock = DockStyle.Fill, .AutoSize = True}
        topRow.Controls.Add(New Label With {
            .AutoSize = True, .Margin = New Padding(0, 6, 4, 0),
            .Text = $"現在の版: {EditionGate.DisplayName}"})
        Dim proButton As New Button With {.Text = "有料版(980円)について", .AutoSize = True}
        AddHandler proButton.Click, AddressOf OnShowProGuide
        topRow.Controls.Add(proButton)
        root.Controls.Add(topRow, 0, 0)

        ' 2段目: 配信時計
        Dim clockRow As New FlowLayoutPanel With {.Dock = DockStyle.Fill, .AutoSize = True}
        clockRow.Controls.Add(New Label With {.Text = "配信タイトル:", .AutoSize = True,
                                              .Margin = New Padding(0, 6, 4, 0)})
        _streamTitleBox = New TextBox With {.Width = 320}
        clockRow.Controls.Add(_streamTitleBox)
        _startButton = New Button With {.Text = "配信開始", .AutoSize = True}
        AddHandler _startButton.Click, AddressOf OnStartStop
        clockRow.Controls.Add(_startButton)
        _pauseButton = New Button With {.Text = "一時停止", .AutoSize = True, .Enabled = False}
        AddHandler _pauseButton.Click, AddressOf OnPauseResume
        clockRow.Controls.Add(_pauseButton)
        _elapsedLabel = New Label With {.Text = "0:00:00", .AutoSize = True,
                                        .Font = New Font("Yu Gothic UI", 20.0F, FontStyle.Bold),
                                        .Margin = New Padding(16, 0, 0, 0)}
        clockRow.Controls.Add(_elapsedLabel)
        root.Controls.Add(clockRow, 0, 1)

        ' 3段目: メモ入力とホットキー設定
        Dim inputPanel As New TableLayoutPanel With {
            .Dock = DockStyle.Fill, .ColumnCount = 3, .AutoSize = True}
        inputPanel.ColumnStyles.Add(New ColumnStyle(SizeType.Percent, 50))
        inputPanel.ColumnStyles.Add(New ColumnStyle(SizeType.Percent, 50))
        inputPanel.ColumnStyles.Add(New ColumnStyle(SizeType.AutoSize))
        _titleBox = New TextBox With {.Dock = DockStyle.Fill}
        _commentBox = New TextBox With {.Dock = DockStyle.Fill}
        inputPanel.Controls.Add(New Label With {.Text = "タイトル(空でも可)", .AutoSize = True}, 0, 0)
        inputPanel.Controls.Add(New Label With {.Text = "コメント", .AutoSize = True}, 1, 0)
        inputPanel.Controls.Add(_titleBox, 0, 1)
        inputPanel.Controls.Add(_commentBox, 1, 1)
        Dim addButton As New Button With {.Text = "メモ追加", .AutoSize = True}
        AddHandler addButton.Click, Sub() AddMarker()
        inputPanel.Controls.Add(addButton, 2, 1)

        Dim hotkeyRow As New FlowLayoutPanel With {.Dock = DockStyle.Fill, .AutoSize = True}
        hotkeyRow.Controls.Add(New Label With {.Text = "ホットキー:", .AutoSize = True,
                                               .Margin = New Padding(0, 6, 4, 0)})
        _ctrlCheck = New CheckBox With {.Text = "Ctrl", .AutoSize = True}
        _altCheck = New CheckBox With {.Text = "Alt", .AutoSize = True}
        _shiftCheck = New CheckBox With {.Text = "Shift", .AutoSize = True}
        hotkeyRow.Controls.Add(_ctrlCheck)
        hotkeyRow.Controls.Add(_altCheck)
        hotkeyRow.Controls.Add(_shiftCheck)
        _keyCombo = New ComboBox With {.DropDownStyle = ComboBoxStyle.DropDownList, .Width = 70}
        For vk As Integer = &H41 To &H5A
            _keyCombo.Items.Add(ChrW(vk).ToString())
        Next
        For i As Integer = 1 To 12
            _keyCombo.Items.Add($"F{i}")
        Next
        hotkeyRow.Controls.Add(_keyCombo)
        Dim applyHotkey As New Button With {.Text = "ホットキー適用", .AutoSize = True}
        AddHandler applyHotkey.Click, AddressOf OnApplyHotkey
        hotkeyRow.Controls.Add(applyHotkey)
        _hotkeyStatus = New Label With {.AutoSize = True, .Margin = New Padding(8, 6, 0, 0)}
        hotkeyRow.Controls.Add(_hotkeyStatus)
        inputPanel.Controls.Add(hotkeyRow, 0, 2)
        inputPanel.SetColumnSpan(hotkeyRow, 3)
        root.Controls.Add(inputPanel, 0, 2)

        ' 4段目: 一覧と有料版の案内
        Dim middle As New TableLayoutPanel With {
            .Dock = DockStyle.Fill, .ColumnCount = 2, .RowCount = 1}
        middle.ColumnStyles.Add(New ColumnStyle(SizeType.Percent, 62))
        middle.ColumnStyles.Add(New ColumnStyle(SizeType.Percent, 38))
        _list = New ListView With {.Dock = DockStyle.Fill, .View = View.Details,
                                   .FullRowSelect = True, .GridLines = True}
        _list.Columns.Add("経過時間", 90)
        _list.Columns.Add("タイトル", 260)
        _list.Columns.Add("コメント", 260)
        middle.Controls.Add(_list, 0, 0)
        Dim guidePanel As New TableLayoutPanel With {
            .Dock = DockStyle.Fill, .ColumnCount = 1, .RowCount = 2}
        guidePanel.RowStyles.Add(New RowStyle(SizeType.AutoSize))
        guidePanel.RowStyles.Add(New RowStyle(SizeType.Percent, 100))
        guidePanel.Controls.Add(New Label With {
            .Text = "チャプター文(有料版、YouTube概要欄用)", .AutoSize = True}, 0, 0)
        Dim guideBox As New TextBox With {.Dock = DockStyle.Fill, .Multiline = True,
                                          .ScrollBars = ScrollBars.Vertical, .ReadOnly = True,
                                          .Text = ProGuideText}
        guidePanel.Controls.Add(guideBox, 0, 1)
        middle.Controls.Add(guidePanel, 1, 0)
        root.Controls.Add(middle, 0, 3)

        ' 5段目: 書き出しと有料版機能の案内ボタン
        Dim bottom As New TableLayoutPanel With {
            .Dock = DockStyle.Fill, .ColumnCount = 1, .RowCount = 2, .AutoSize = True}
        Dim exportRow As New FlowLayoutPanel With {.Dock = DockStyle.Fill, .AutoSize = True}
        Dim deleteButton As New Button With {.Text = "選択メモを削除", .AutoSize = True}
        AddHandler deleteButton.Click, AddressOf OnDeleteSelected
        exportRow.Controls.Add(deleteButton)
        Dim restoreButton As New Button With {.Text = "前回のメモを復元", .AutoSize = True}
        AddHandler restoreButton.Click, AddressOf OnRestoreAutosave
        exportRow.Controls.Add(restoreButton)
        Dim txtButton As New Button With {.Text = "テキスト書き出し", .AutoSize = True}
        AddHandler txtButton.Click, Sub() ExportFile(isCsv:=False)
        exportRow.Controls.Add(txtButton)
        Dim csvButton As New Button With {.Text = "CSV書き出し", .AutoSize = True}
        AddHandler csvButton.Click, Sub() ExportFile(isCsv:=True)
        exportRow.Controls.Add(csvButton)
        Dim chapterButton As New Button With {.Text = "チャプター文をコピー(有料版)", .AutoSize = True}
        AddHandler chapterButton.Click, AddressOf OnShowProGuide
        exportRow.Controls.Add(chapterButton)
        Dim discordButton As New Button With {.Text = "Discordへ共有(有料版)", .AutoSize = True}
        AddHandler discordButton.Click, AddressOf OnShowProGuide
        exportRow.Controls.Add(discordButton)
        bottom.Controls.Add(exportRow, 0, 0)

        _statusLabel = New Label With {.Dock = DockStyle.Fill, .AutoSize = True,
                                       .Text = "配信開始を押してから、ホットキーで場面をメモできます。"}
        bottom.Controls.Add(_statusLabel, 0, 1)
        root.Controls.Add(bottom, 0, 4)
    End Sub

    Private Sub OnShowProGuide(sender As Object, e As EventArgs)
        MessageBox.Show(ProGuideText, "切り抜きマーカー 有料版について",
                        MessageBoxButtons.OK, MessageBoxIcon.Information)
    End Sub

    ' ---------------- ホットキー ----------------

    Private Sub ApplyHotkeyToUi()
        _ctrlCheck.Checked = (_settings.HotkeyModifiers And HotkeyMod.Control) <> 0
        _altCheck.Checked = (_settings.HotkeyModifiers And HotkeyMod.Alt) <> 0
        _shiftCheck.Checked = (_settings.HotkeyModifiers And HotkeyMod.Shift) <> 0
        Dim keyName = HotkeyText.KeyName(_settings.HotkeyKey)
        If _keyCombo.Items.Contains(keyName) Then _keyCombo.SelectedItem = keyName
    End Sub

    Private Function CurrentModifiers() As Integer
        Dim mods As Integer = 0
        If _ctrlCheck.Checked Then mods = mods Or HotkeyMod.Control
        If _altCheck.Checked Then mods = mods Or HotkeyMod.Alt
        If _shiftCheck.Checked Then mods = mods Or HotkeyMod.Shift
        Return mods
    End Function

    Private Function CurrentVirtualKey() As Integer
        Dim name = If(TryCast(_keyCombo.SelectedItem, String), "M")
        If name.Length = 1 Then Return AscW(name)
        If name.StartsWith("F", StringComparison.Ordinal) Then
            Dim n As Integer
            If Integer.TryParse(name.Substring(1), n) Then Return &H70 + n - 1
        End If
        Return &H4D
    End Function

    Private Sub RegisterCurrentHotkey()
        Dim ok = _hotkey.Register(_settings.HotkeyModifiers, _settings.HotkeyKey)
        Dim desc = HotkeyText.Describe(_settings.HotkeyModifiers, _settings.HotkeyKey)
        _hotkeyStatus.Text = If(ok, $"登録済み: {desc}",
                                $"登録失敗: {desc} (他ソフトと競合しているかもしれません)")
        _hotkeyStatus.ForeColor = If(ok, Color.DarkGreen, Color.Firebrick)
    End Sub

    Private Sub OnApplyHotkey(sender As Object, e As EventArgs)
        _settings.HotkeyModifiers = CurrentModifiers()
        _settings.HotkeyKey = CurrentVirtualKey()
        SaveSettings()
        RegisterCurrentHotkey()
    End Sub

    ' ---------------- 時計とメモ ----------------

    Private Sub OnStartStop(sender As Object, e As EventArgs)
        If _clock.IsRunning OrElse _clock.Elapsed(DateTime.Now) > TimeSpan.Zero Then
            _clock.Reset()
            _startButton.Text = "配信開始"
            _pauseButton.Enabled = False
            _pauseButton.Text = "一時停止"
            SetStatus("時計をリセットしました。メモは残っています。")
        Else
            _clock.Start(DateTime.Now)
            _startButton.Text = "リセット"
            _pauseButton.Enabled = True
            SetStatus("配信中です。ホットキーで場面をメモできます。")
        End If
        UpdateElapsedLabel()
    End Sub

    Private Sub OnPauseResume(sender As Object, e As EventArgs)
        If _clock.IsRunning Then
            _clock.Pause(DateTime.Now)
            _pauseButton.Text = "再開"
        Else
            _clock.Resume(DateTime.Now)
            _pauseButton.Text = "一時停止"
        End If
    End Sub

    Private Sub OnTimerTick(sender As Object, e As EventArgs)
        UpdateElapsedLabel()
    End Sub

    Private Sub UpdateElapsedLabel()
        _elapsedLabel.Text = TimeFormat.FormatHms(_clock.Elapsed(DateTime.Now))
    End Sub

    Private Sub OnHotkeyPressed(sender As Object, e As EventArgs)
        AddMarker()
        SystemSounds.Asterisk.Play()
    End Sub

    Private Sub AddMarker()
        Dim elapsed = _clock.Elapsed(DateTime.Now)
        Dim entry = _book.Add(elapsed, _titleBox.Text, _commentBox.Text)
        _book.StreamTitle = _streamTitleBox.Text.Trim()
        _titleBox.Clear()
        _commentBox.Clear()
        RefreshList()
        Autosave()
        SetStatus($"メモしました: {TimeFormat.FormatElapsed(entry.Elapsed)} {entry.DisplayTitle(_book.Markers.Count)}")
    End Sub

    Private Sub OnDeleteSelected(sender As Object, e As EventArgs)
        If _list.SelectedItems.Count = 0 Then Return
        Dim id = TryCast(_list.SelectedItems(0).Tag, String)
        If id IsNot Nothing AndAlso _book.Remove(id) Then
            RefreshList()
            Autosave()
            SetStatus("選択したメモを削除しました。")
        End If
    End Sub

    Private Sub OnRestoreAutosave(sender As Object, e As EventArgs)
        Dim loaded = SettingsStore.LoadSession(SettingsStore.DefaultAutosavePath())
        If loaded Is Nothing OrElse loaded.Markers.Count = 0 Then
            SetStatus("復元できる前回のメモがありません。")
            Return
        End If
        _book.Markers = loaded.Markers
        _book.StreamTitle = loaded.StreamTitle
        _streamTitleBox.Text = loaded.StreamTitle
        RefreshList()
        SetStatus($"前回のメモを{_book.Markers.Count}件復元しました。")
    End Sub

    Private Sub RefreshList()
        _list.BeginUpdate()
        _list.Items.Clear()
        Dim index As Integer = 0
        For Each marker In _book.Sorted()
            index += 1
            Dim item As New ListViewItem(TimeFormat.FormatHms(marker.Elapsed)) With {.Tag = marker.Id}
            item.SubItems.Add(marker.DisplayTitle(index))
            item.SubItems.Add(If(marker.Comment, ""))
            _list.Items.Add(item)
        Next
        _list.EndUpdate()
    End Sub

    ' ---------------- 書き出し ----------------

    Private Sub ExportFile(isCsv As Boolean)
        If _book.Markers.Count = 0 Then
            SetStatus("メモがまだありません。")
            Return
        End If
        _book.StreamTitle = _streamTitleBox.Text.Trim()
        Using dialog As New SaveFileDialog()
            dialog.Filter = If(isCsv, "CSVファイル (*.csv)|*.csv", "テキストファイル (*.txt)|*.txt")
            dialog.FileName = $"clip-marker-{DateTime.Now:yyyyMMdd-HHmmss}." & If(isCsv, "csv", "txt")
            If dialog.ShowDialog(Me) <> DialogResult.OK Then Return
            Dim content = If(isCsv, ExportService.ToCsv(_book), ExportService.ToText(_book))
            ExportService.SaveUtf8Bom(dialog.FileName, content)
            SetStatus($"書き出しました: {dialog.FileName}")
        End Using
    End Sub

    ' ---------------- 保存と終了 ----------------

    Private Sub SaveSettings()
        Try
            SettingsStore.SaveSettings(SettingsStore.DefaultSettingsPath(), _settings)
        Catch ex As Exception
            SetStatus($"設定の保存に失敗しました: {ex.Message}")
        End Try
    End Sub

    Private Sub Autosave()
        Try
            SettingsStore.SaveSession(SettingsStore.DefaultAutosavePath(), _book)
        Catch
            ' 自動保存の失敗で配信中の操作を止めない
        End Try
    End Sub

    Private Sub SetStatus(message As String)
        _statusLabel.Text = message
    End Sub

    Protected Overrides Sub OnFormClosed(e As FormClosedEventArgs)
        _timer.Stop()
        _hotkey.Dispose()
        SaveSettings()
        MyBase.OnFormClosed(e)
    End Sub

End Class
