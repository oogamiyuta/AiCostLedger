Imports System.Globalization

''' <summary>
''' 台帳の検証・集計・絞り込み(ロジック層。UIに依存しない)。
''' 金額はすべて円。外部送信・API接続は一切行わない(手入力/取り込みのみ)。
''' </summary>
Public Module LedgerEngine

    Public ReadOnly Categories As String() = {"サブスク", "API", "その他"}

    ''' <summary>年月文字列 "yyyy-MM" が正しいか。2000〜2100年、01〜12月。</summary>
    Public Function IsValidYearMonth(text As String) As Boolean
        If String.IsNullOrWhiteSpace(text) Then Return False
        Dim t = text.Trim()
        If t.Length <> 7 OrElse t(4) <> "-"c Then Return False
        Dim year As Integer, month As Integer
        If Not Integer.TryParse(t.Substring(0, 4), year) Then Return False
        If Not Integer.TryParse(t.Substring(5, 2), month) Then Return False
        Return year >= 2000 AndAlso year <= 2100 AndAlso month >= 1 AndAlso month <= 12
    End Function

    ''' <summary>日付文字列(yyyy-MM-dd / yyyy/MM/dd)や年月から "yyyy-MM" を取り出す。失敗時は空文字。</summary>
    Public Function NormalizeYearMonth(text As String) As String
        If String.IsNullOrWhiteSpace(text) Then Return ""
        Dim t = text.Trim().Replace("/"c, "-"c)
        If IsValidYearMonth(t) Then Return t
        Dim d As DateTime
        If DateTime.TryParseExact(t, "yyyy-M-d", CultureInfo.InvariantCulture,
                                  DateTimeStyles.None, d) Then
            Return d.ToString("yyyy-MM", CultureInfo.InvariantCulture)
        End If
        If t.Length >= 7 AndAlso IsValidYearMonth(t.Substring(0, 7)) Then
            Return t.Substring(0, 7)
        End If
        Return ""
    End Function

    ''' <summary>1件の入力検証。問題がなければ Nothing、あれば日本語のエラー文。</summary>
    Public Function ValidateEntry(entry As LedgerEntry) As String
        If entry Is Nothing Then Return "データがありません。"
        If Not IsValidYearMonth(entry.YearMonth) Then
            Return "年月は 2026-12 の形式で入力してください。"
        End If
        If String.IsNullOrWhiteSpace(entry.Service) Then
            Return "サービス名を入力してください。"
        End If
        If Not Categories.Contains(entry.Category) Then
            Return "区分は サブスク / API / その他 から選んでください。"
        End If
        If String.IsNullOrWhiteSpace(entry.Purpose) Then
            Return "用途を入力してください(例: 開発、動画制作)。"
        End If
        If entry.AmountYen = 0D Then
            Return "金額が0円です。金額を入力してください(返金・クレジットはマイナス)。"
        End If
        If Math.Abs(entry.AmountYen) > 100000000D Then
            Return "金額が大きすぎます。入力を確認してください。"
        End If
        Return Nothing
    End Function

    ''' <summary>金額文字列を円として読む。"1,980" "1980円" "¥1,980" "-500" に対応。</summary>
    Public Function TryParseYen(text As String, ByRef value As Decimal) As Boolean
        value = 0D
        If String.IsNullOrWhiteSpace(text) Then Return False
        Dim t = text.Trim().Replace(",", "").Replace("円", "").Replace("¥", "").Replace("￥", "").Trim()
        Return Decimal.TryParse(t, NumberStyles.AllowLeadingSign Or NumberStyles.AllowDecimalPoint,
                                CultureInfo.InvariantCulture, value)
    End Function

    Public Function GrandTotal(entries As IEnumerable(Of LedgerEntry)) As Decimal
        Return entries.Sum(Function(e) e.AmountYen)
    End Function

    Public Function MonthTotal(entries As IEnumerable(Of LedgerEntry), yearMonth As String) As Decimal
        Return entries.Where(Function(e) e.YearMonth = yearMonth).Sum(Function(e) e.AmountYen)
    End Function

    ''' <summary>月別集計(年月昇順)。</summary>
    Public Function MonthlyTotals(entries As IEnumerable(Of LedgerEntry)) As List(Of SummaryRow)
        Return GroupTotals(entries, Function(e) e.YearMonth).
            OrderBy(Function(r) r.Key, StringComparer.Ordinal).ToList()
    End Function

    ''' <summary>用途別集計(合計の大きい順)。</summary>
    Public Function PurposeTotals(entries As IEnumerable(Of LedgerEntry)) As List(Of SummaryRow)
        Return GroupTotals(entries, Function(e) e.Purpose).
            OrderByDescending(Function(r) r.TotalYen).ToList()
    End Function

    ''' <summary>区分別集計(サブスク→API→その他 の順)。</summary>
    Public Function CategoryTotals(entries As IEnumerable(Of LedgerEntry)) As List(Of SummaryRow)
        Dim rows = GroupTotals(entries, Function(e) e.Category)
        Return rows.OrderBy(Function(r) Array.IndexOf(Categories, r.Key)).ToList()
    End Function

    ''' <summary>サービス別集計(合計の大きい順)。</summary>
    Public Function ServiceTotals(entries As IEnumerable(Of LedgerEntry)) As List(Of SummaryRow)
        Return GroupTotals(entries, Function(e) e.Service).
            OrderByDescending(Function(r) r.TotalYen).ToList()
    End Function

    Private Function GroupTotals(entries As IEnumerable(Of LedgerEntry),
                                 keyOf As Func(Of LedgerEntry, String)) As List(Of SummaryRow)
        Dim map As New Dictionary(Of String, SummaryRow)(StringComparer.Ordinal)
        For Each e In entries
            Dim key = If(keyOf(e), "").Trim()
            If key = "" Then key = "(未入力)"
            Dim row As SummaryRow = Nothing
            If Not map.TryGetValue(key, row) Then
                row = New SummaryRow With {.Key = key}
                map(key) = row
            End If
            row.TotalYen += e.AmountYen
            row.Count += 1
        Next
        Return map.Values.ToList()
    End Function

    ''' <summary>年月・用途・区分・キーワードで絞り込む(空文字は条件なし)。</summary>
    Public Function Filter(entries As IEnumerable(Of LedgerEntry),
                           Optional yearMonth As String = "",
                           Optional purpose As String = "",
                           Optional category As String = "",
                           Optional keyword As String = "") As List(Of LedgerEntry)
        Dim q = entries.AsEnumerable()
        If yearMonth <> "" Then q = q.Where(Function(e) e.YearMonth = yearMonth)
        If purpose <> "" Then q = q.Where(Function(e) e.Purpose = purpose)
        If category <> "" Then q = q.Where(Function(e) e.Category = category)
        If keyword <> "" Then
            q = q.Where(Function(e) e.Service.Contains(keyword) OrElse
                                     e.Purpose.Contains(keyword) OrElse
                                     e.Memo.Contains(keyword))
        End If
        Return SortEntries(q)
    End Function

    ''' <summary>年月→サービス名の順に並べる。</summary>
    Public Function SortEntries(entries As IEnumerable(Of LedgerEntry)) As List(Of LedgerEntry)
        Return entries.OrderBy(Function(e) e.YearMonth, StringComparer.Ordinal).
                       ThenBy(Function(e) e.Service, StringComparer.Ordinal).ToList()
    End Function

    ''' <summary>重複らしい既存行を探す(同じ年月・サービス・区分・用途・金額)。</summary>
    Public Function FindDuplicate(entries As IEnumerable(Of LedgerEntry),
                                  candidate As LedgerEntry) As LedgerEntry
        Return entries.FirstOrDefault(
            Function(e) e.Id <> candidate.Id AndAlso
                        e.YearMonth = candidate.YearMonth AndAlso
                        e.Service = candidate.Service AndAlso
                        e.Category = candidate.Category AndAlso
                        e.Purpose = candidate.Purpose AndAlso
                        e.AmountYen = candidate.AmountYen)
    End Function

    ''' <summary>画面表示・検証用のダミーデータ(実在の課金額ではない)。</summary>
    Public Function DummyData() As List(Of LedgerEntry)
        Dim list As New List(Of LedgerEntry) From {
            New LedgerEntry With {.YearMonth = "2026-10", .Service = "サンプルAIチャット", .Category = "サブスク", .Purpose = "調べもの", .AmountYen = 1000D, .Memo = "ダミー"},
            New LedgerEntry With {.YearMonth = "2026-10", .Service = "サンプル画像生成", .Category = "サブスク", .Purpose = "動画制作", .AmountYen = 2000D, .Memo = "ダミー"},
            New LedgerEntry With {.YearMonth = "2026-10", .Service = "サンプルAPI", .Category = "API", .Purpose = "開発", .AmountYen = 500D, .Memo = "ダミー"},
            New LedgerEntry With {.YearMonth = "2026-11", .Service = "サンプルAIチャット", .Category = "サブスク", .Purpose = "調べもの", .AmountYen = 1000D, .Memo = "ダミー"},
            New LedgerEntry With {.YearMonth = "2026-11", .Service = "サンプル画像生成", .Category = "サブスク", .Purpose = "動画制作", .AmountYen = 2000D, .Memo = "ダミー"},
            New LedgerEntry With {.YearMonth = "2026-11", .Service = "サンプルAPI", .Category = "API", .Purpose = "開発", .AmountYen = 800D, .Memo = "ダミー"},
            New LedgerEntry With {.YearMonth = "2026-12", .Service = "サンプルAIチャット", .Category = "サブスク", .Purpose = "調べもの", .AmountYen = 1000D, .Memo = "ダミー"},
            New LedgerEntry With {.YearMonth = "2026-12", .Service = "サンプル動画生成", .Category = "サブスク", .Purpose = "動画制作", .AmountYen = 3000D, .Memo = "ダミー"},
            New LedgerEntry With {.YearMonth = "2026-12", .Service = "サンプルAPI", .Category = "API", .Purpose = "開発", .AmountYen = 1200D, .Memo = "ダミー"}
        }
        Return list
    End Function
End Module

''' <summary>
''' 削除・取り込みなどの「元に戻す」用スナップショット。
''' 変更前の台帳全体を保持し、Undoでそのまま復元する。
''' </summary>
Public Class LedgerHistory
    Private ReadOnly _stack As New Stack(Of List(Of LedgerEntry))

    Public ReadOnly Property CanUndo As Boolean
        Get
            Return _stack.Count > 0
        End Get
    End Property

    ''' <summary>変更前の状態を保存する(深いコピー)。</summary>
    Public Sub Push(entries As IEnumerable(Of LedgerEntry))
        _stack.Push(entries.Select(Function(e) e.Clone()).ToList())
    End Sub

    ''' <summary>直前の状態を取り出す。なければ Nothing。</summary>
    Public Function Undo() As List(Of LedgerEntry)
        If _stack.Count = 0 Then Return Nothing
        Return _stack.Pop()
    End Function

    Public Sub Clear()
        _stack.Clear()
    End Sub
End Class
