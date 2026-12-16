' 無料版/有料版の出し分け(無料版ビルド)。
' 無料版: ホットキー記録、テキスト/CSV書き出し。
' 有料版(980円、BOOTHで販売): チャプター文の自動整形、Discord共有、
' 配信プロファイル切り替え、タグ付け。有料版の実装はこのリポジトリには含まれず、
' 無料版では案内表示のみ行う。版はビルドで固定され、実行時の切替はない。

Public Enum Edition
    Free = 0
    Pro = 1
End Enum

Public Module EditionGate

    Public ReadOnly Property Current As Edition
        Get
            Return Edition.Free
        End Get
    End Property

    Public ReadOnly Property IsPro As Boolean
        Get
            Return False
        End Get
    End Property

    Public ReadOnly Property DisplayName As String
        Get
            Return "無料版"
        End Get
    End Property

    ' --- 無料版で使えるもの ---
    Public ReadOnly Property CanRecordHotkey As Boolean
        Get
            Return True
        End Get
    End Property

    Public ReadOnly Property CanExportText As Boolean
        Get
            Return True
        End Get
    End Property

    Public ReadOnly Property CanExportCsv As Boolean
        Get
            Return True
        End Get
    End Property

    ' --- 有料版のみ(無料版では案内表示だけ) ---
    Public ReadOnly Property CanUseChapterFormat As Boolean
        Get
            Return False
        End Get
    End Property

    Public ReadOnly Property CanUseDiscordShare As Boolean
        Get
            Return False
        End Get
    End Property

    Public ReadOnly Property CanUseProfiles As Boolean
        Get
            Return False
        End Get
    End Property

    Public ReadOnly Property CanUseTags As Boolean
        Get
            Return False
        End Get
    End Property

    ' --- カテゴリ/OBS基準/トースト/遡り補正は無料版でも使える ---
    Public ReadOnly Property CanUseCategoryHotkeys As Boolean
        Get
            Return True
        End Get
    End Property

    Public ReadOnly Property CanUseObsTimeBase As Boolean
        Get
            Return True
        End Get
    End Property

    ' --- 編集ソフト用出力/重要度/OBS自動同期は有料版のみ ---
    Public ReadOnly Property CanUseEditorExport As Boolean
        Get
            Return False
        End Get
    End Property

    Public ReadOnly Property CanUseImportanceHotkeys As Boolean
        Get
            Return False
        End Get
    End Property

    Public ReadOnly Property CanUseObsAutoSync As Boolean
        Get
            Return False
        End Get
    End Property

End Module
