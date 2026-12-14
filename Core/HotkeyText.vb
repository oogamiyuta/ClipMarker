''' <summary>ホットキー表示名の整形。</summary>
Public Module HotkeyText

    Public Function Describe(modifiers As Integer, virtualKey As Integer) As String
        Dim parts As New List(Of String)
        If (modifiers And HotkeyMod.Control) <> 0 Then parts.Add("Ctrl")
        If (modifiers And HotkeyMod.Alt) <> 0 Then parts.Add("Alt")
        If (modifiers And HotkeyMod.Shift) <> 0 Then parts.Add("Shift")
        If (modifiers And HotkeyMod.Win) <> 0 Then parts.Add("Win")
        parts.Add(KeyName(virtualKey))
        Return String.Join("+", parts)
    End Function

    Public Function KeyName(virtualKey As Integer) As String
        If virtualKey >= &H41 AndAlso virtualKey <= &H5A Then
            Return ChrW(virtualKey).ToString()
        End If
        If virtualKey >= &H30 AndAlso virtualKey <= &H39 Then
            Return ChrW(virtualKey).ToString()
        End If
        If virtualKey >= &H70 AndAlso virtualKey <= &H7B Then
            Return $"F{virtualKey - &H70 + 1}"
        End If
        Return $"VK{virtualKey:X2}"
    End Function

End Module
