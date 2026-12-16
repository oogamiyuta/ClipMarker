Imports System.ComponentModel
Imports System.Drawing
Imports System.Runtime.InteropServices
Imports System.Windows.Forms

''' <summary>
''' 登録確認トースト。SetWindowDisplayAffinity(WDA_EXCLUDEFROMCAPTURE)で
''' 画面キャプチャ(OBSの画面キャプチャ等)に映らないようにする。
''' 対応していない環境では WDA_MONITOR に落とし、それも駄目なら通常表示する。
''' </summary>
Public Class ToastForm
    Inherits Form

    Private Const WdaMonitor As UInteger = &H1
    Private Const WdaExcludeFromCapture As UInteger = &H11

    <DllImport("user32.dll", SetLastError:=True)>
    Private Shared Function SetWindowDisplayAffinity(hWnd As IntPtr,
                                                     affinity As UInteger) As Boolean
    End Function

    Private ReadOnly _label As New Label With {
        .Dock = DockStyle.Fill, .TextAlign = ContentAlignment.MiddleLeft,
        .Font = New Font("Yu Gothic UI", 11.0F, FontStyle.Bold),
        .ForeColor = Color.White, .Padding = New Padding(12, 6, 12, 6)}
    Private ReadOnly _timer As New Timer() With {.Interval = 2500}

    ''' <summary>キャプチャ除外が効いたか(効かない環境でも表示自体はする)。</summary>
    <DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)>
    Public Property CaptureExcluded As Boolean

    Public Sub New()
        FormBorderStyle = FormBorderStyle.None
        ShowInTaskbar = False
        TopMost = True
        StartPosition = FormStartPosition.Manual
        BackColor = Color.FromArgb(38, 38, 38)
        Size = New Size(420, 56)
        Controls.Add(_label)
        AddHandler _timer.Tick, Sub()
                                    _timer.Stop()
                                    Hide()
                                End Sub
        AddHandler Click, Sub() Hide()
        AddHandler _label.Click, Sub() Hide()
    End Sub

    Protected Overrides ReadOnly Property ShowWithoutActivation As Boolean
        Get
            Return True
        End Get
    End Property

    Public Sub ShowMessage(message As String)
        _label.Text = message
        Dim area = Screen.PrimaryScreen.WorkingArea
        Location = New Point(area.Right - Width - 16, area.Bottom - Height - 16)
        If Not Visible Then Show()
        ApplyCaptureExclusion()
        _timer.Stop()
        _timer.Start()
    End Sub

    Private Sub ApplyCaptureExclusion()
        Try
            CaptureExcluded = SetWindowDisplayAffinity(Handle, WdaExcludeFromCapture)
            If Not CaptureExcluded Then
                CaptureExcluded = SetWindowDisplayAffinity(Handle, WdaMonitor)
            End If
        Catch
            CaptureExcluded = False
        End Try
    End Sub

    Protected Overrides Sub OnFormClosed(e As FormClosedEventArgs)
        _timer.Stop()
        _timer.Dispose()
        MyBase.OnFormClosed(e)
    End Sub

End Class
