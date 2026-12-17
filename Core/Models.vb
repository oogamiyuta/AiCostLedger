''' <summary>台帳の1行(AIサブスク/API料金の1件)。金額は円。返金・クレジットはマイナスで記録する。</summary>
Public Class LedgerEntry
    Public Property Id As String = Guid.NewGuid().ToString("N")
    ''' <summary>対象年月。"2026-12" 形式。</summary>
    Public Property YearMonth As String = ""
    ''' <summary>サービス名(例: サンプルAIチャット)。</summary>
    Public Property Service As String = ""
    ''' <summary>区分。サブスク / API / その他。</summary>
    Public Property Category As String = "サブスク"
    ''' <summary>用途(例: 開発、動画制作、調べもの)。自由入力。</summary>
    Public Property Purpose As String = ""
    ''' <summary>金額(円)。</summary>
    Public Property AmountYen As Decimal = 0D
    Public Property Memo As String = ""

    Public Function Clone() As LedgerEntry
        Return New LedgerEntry With {
            .Id = Id, .YearMonth = YearMonth, .Service = Service,
            .Category = Category, .Purpose = Purpose,
            .AmountYen = AmountYen, .Memo = Memo}
    End Function

    Public Overrides Function ToString() As String
        Return $"{YearMonth} {Service} {Category} {Purpose} {AmountYen:#,##0}円"
    End Function
End Class

''' <summary>集計結果の1行(キー・合計・件数)。</summary>
Public Class SummaryRow
    Public Property Key As String = ""
    Public Property TotalYen As Decimal = 0D
    Public Property Count As Integer = 0
End Class
