Imports System.Runtime.InteropServices
Imports System.Windows.Forms

''' <summary>
''' グローバルホットキー(RegisterHotKey)。配信ソフトやゲームにフォーカスがある間も拾える。
''' 登録に失敗したら(他ソフトと競合など) False を返すので、画面側で知らせる。
''' </summary>
Public Class HotkeyManager
    Inherits NativeWindow
    Implements IDisposable

    Private Const WM_HOTKEY As Integer = &H312
    Private Const HotkeyId As Integer = &H434D ' "CM"

    <DllImport("user32.dll", SetLastError:=True)>
    Private Shared Function RegisterHotKey(hWnd As IntPtr, id As Integer,
                                           fsModifiers As UInteger, vk As UInteger) As Boolean
    End Function

    <DllImport("user32.dll", SetLastError:=True)>
    Private Shared Function UnregisterHotKey(hWnd As IntPtr, id As Integer) As Boolean
    End Function

    Public Event HotkeyPressed As EventHandler

    Private _registered As Boolean = False

    Public Sub New()
        CreateHandle(New CreateParams())
    End Sub

    Public Function Register(modifiers As Integer, virtualKey As Integer) As Boolean
        Unregister()
        If virtualKey <= 0 Then Return False
        _registered = RegisterHotKey(Handle, HotkeyId,
                                     CUInt(modifiers Or HotkeyMod.NoRepeat),
                                     CUInt(virtualKey))
        Return _registered
    End Function

    Public Sub Unregister()
        If _registered Then
            UnregisterHotKey(Handle, HotkeyId)
            _registered = False
        End If
    End Sub

    Protected Overrides Sub WndProc(ByRef m As Message)
        If m.Msg = WM_HOTKEY AndAlso m.WParam.ToInt32() = HotkeyId Then
            RaiseEvent HotkeyPressed(Me, EventArgs.Empty)
        End If
        MyBase.WndProc(m)
    End Sub

    Public Sub Dispose() Implements IDisposable.Dispose
        Unregister()
        DestroyHandle()
    End Sub

End Class
