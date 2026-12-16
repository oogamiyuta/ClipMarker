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
    ''' <summary>通常メモのホットキーID。カテゴリは CategoryIdBase+番号、取消は UndoId。</summary>
    Public Const MainId As Integer = &H434D ' "CM"
    Public Const CategoryIdBase As Integer = &H4400
    Public Const UndoId As Integer = &H4500

    <DllImport("user32.dll", SetLastError:=True)>
    Private Shared Function RegisterHotKey(hWnd As IntPtr, id As Integer,
                                           fsModifiers As UInteger, vk As UInteger) As Boolean
    End Function

    <DllImport("user32.dll", SetLastError:=True)>
    Private Shared Function UnregisterHotKey(hWnd As IntPtr, id As Integer) As Boolean
    End Function

    Public Event HotkeyPressed As EventHandler
    ''' <summary>どのホットキーが押されたかをIDで知らせる(カテゴリ/取消用)。</summary>
    Public Event HotkeyPressedById As EventHandler(Of Integer)

    Private ReadOnly _registeredIds As New HashSet(Of Integer)

    Public Sub New()
        CreateHandle(New CreateParams())
    End Sub

    ''' <summary>通常メモのホットキーだけを差し替える(カテゴリ等は残る)。</summary>
    Public Function Register(modifiers As Integer, virtualKey As Integer) As Boolean
        Return Register(MainId, modifiers, virtualKey)
    End Function

    Public Function Register(id As Integer, modifiers As Integer,
                             virtualKey As Integer) As Boolean
        Unregister(id)
        If virtualKey <= 0 Then Return False
        Dim ok = RegisterHotKey(Handle, id,
                                CUInt(modifiers Or HotkeyMod.NoRepeat),
                                CUInt(virtualKey))
        If ok Then _registeredIds.Add(id)
        Return ok
    End Function

    Public Sub Unregister(id As Integer)
        If _registeredIds.Contains(id) Then
            UnregisterHotKey(Handle, id)
            _registeredIds.Remove(id)
        End If
    End Sub

    Public Sub Unregister()
        For Each id In _registeredIds.ToList()
            UnregisterHotKey(Handle, id)
        Next
        _registeredIds.Clear()
    End Sub

    Protected Overrides Sub WndProc(ByRef m As Message)
        If m.Msg = WM_HOTKEY Then
            Dim id = m.WParam.ToInt32()
            If id = MainId Then RaiseEvent HotkeyPressed(Me, EventArgs.Empty)
            RaiseEvent HotkeyPressedById(Me, id)
        End If
        MyBase.WndProc(m)
    End Sub

    Public Sub Dispose() Implements IDisposable.Dispose
        Unregister()
        DestroyHandle()
    End Sub

End Class
