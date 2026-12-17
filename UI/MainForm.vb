Imports System.Drawing
Imports System.IO
Imports System.Windows.Forms

''' <summary>
''' AI利用コスト台帳(無料版)メイン画面。
''' 手入力台帳 + 月別/用途別/区分別集計の表示。
''' CSV取り込み・予算アラート・年次比較・レポート出力は有料版(Pro)の機能。
''' </summary>
Public Class MainForm
    Inherits Form

    Protected Entries As New List(Of LedgerEntry)
    Protected ReadOnly History As New LedgerHistory
    Protected DemoMode As Boolean = False
    Protected EditingId As String = ""

    Protected ReadOnly Grid As New DataGridView
    Protected ReadOnly TxtYearMonth As New TextBox
    Protected ReadOnly TxtService As New TextBox
    Protected ReadOnly CmbCategory As New ComboBox
    Protected ReadOnly CmbPurpose As New ComboBox
    Protected ReadOnly NumAmount As New NumericUpDown
    Protected ReadOnly TxtMemo As New TextBox
    Protected ReadOnly BtnAdd As New Button
    Protected ReadOnly BtnDelete As New Button
    Protected ReadOnly BtnUndo As New Button
    Protected ReadOnly CmbFilterMonth As New ComboBox
    Protected ReadOnly CmbFilterPurpose As New ComboBox
    Protected ReadOnly LblTotal As New Label
    Protected ReadOnly TxtSummary As New TextBox
    Protected ReadOnly LblStatus As New Label

    Public Sub New()
        Text = Edition.AppName & "  v" & Edition.VersionText
        ClientSize = New Size(1080, 600)
        MinimumSize = New Size(900, 540)
        StartPosition = FormStartPosition.CenterScreen
        Font = New Font("Yu Gothic UI", 9.5F)
        BuildLayout()
        LoadFromStore()
        RefreshAll()
    End Sub

    ''' <summary>商品画像・確認用にダミーデータを表示する(保存はしない)。</summary>
    Public Sub LoadDemoData()
        DemoMode = True
        Entries = LedgerEngine.DummyData()
        History.Clear()
        RefreshAll()
        ' 画面画像(DrawToBitmap)でDropDownListの文字が描かれないため、表示用に切り替える
        CmbCategory.DropDownStyle = ComboBoxStyle.DropDown
        CmbCategory.Text = "サブスク"
        CmbFilterMonth.DropDownStyle = ComboBoxStyle.DropDown
        CmbFilterMonth.Text = "すべての月"
        CmbFilterPurpose.DropDownStyle = ComboBoxStyle.DropDown
        CmbFilterPurpose.Text = "すべての用途"
        LblStatus.Text = "ダミーデータ表示中(保存されません)"
    End Sub

    Protected Overridable Sub BuildLayout()
        Dim header As New Label With {
            .Text = "AIサブスクとAPI料金を、月別・用途別に見える化する台帳",
            .Font = New Font("Yu Gothic UI", 13.0F, FontStyle.Bold),
            .AutoSize = True, .Location = New Point(14, 10)}
        Controls.Add(header)

        LblTotal.Font = New Font("Yu Gothic UI", 12.0F, FontStyle.Bold)
        LblTotal.AutoSize = True
        LblTotal.Location = New Point(14, 40)
        Controls.Add(LblTotal)

        ' ---- 入力欄 ----
        Dim inputBox As New GroupBox With {
            .Text = "手入力で追加(行を選ぶと編集できます)",
            .Location = New Point(14, 70), .Size = New Size(700, 118)}
        Controls.Add(inputBox)
        AddField(inputBox, "年月", TxtYearMonth, 12, 78)
        TxtYearMonth.Text = DateTime.Now.ToString("yyyy-MM")
        AddField(inputBox, "サービス名", TxtService, 102, 168)
        AddField(inputBox, "区分", CmbCategory, 282, 86)
        CmbCategory.DropDownStyle = ComboBoxStyle.DropDownList
        CmbCategory.Items.AddRange(LedgerEngine.Categories)
        CmbCategory.Text = "サブスク"
        AddField(inputBox, "用途", CmbPurpose, 380, 110)
        CmbPurpose.Items.AddRange(New String() {"開発", "動画制作", "調べもの", "文章作成", "画像生成", "その他"})
        CmbPurpose.Text = "開発"
        AddField(inputBox, "金額(円)", NumAmount, 502, 100)
        NumAmount.Minimum = -100000000D
        NumAmount.Maximum = 100000000D
        NumAmount.ThousandsSeparator = True
        AddField(inputBox, "メモ", TxtMemo, 12, 300, 66)
        BtnAdd.Text = "追加する"
        BtnAdd.Location = New Point(330, 80)
        BtnAdd.Size = New Size(110, 30)
        AddHandler BtnAdd.Click, AddressOf OnAddClick
        inputBox.Controls.Add(BtnAdd)
        Dim btnClear As New Button With {.Text = "入力クリア", .Location = New Point(448, 80), .Size = New Size(100, 30)}
        AddHandler btnClear.Click, Sub() ClearInput()
        inputBox.Controls.Add(btnClear)

        ' ---- 絞り込み・操作 ----
        Dim filterLabel As New Label With {.Text = "絞り込み:", .AutoSize = True, .Location = New Point(14, 200)}
        Controls.Add(filterLabel)
        CmbFilterMonth.DropDownStyle = ComboBoxStyle.DropDownList
        CmbFilterMonth.Location = New Point(78, 196)
        CmbFilterMonth.Size = New Size(120, 26)
        AddHandler CmbFilterMonth.SelectedIndexChanged, Sub() RefreshGrid()
        Controls.Add(CmbFilterMonth)
        CmbFilterPurpose.DropDownStyle = ComboBoxStyle.DropDownList
        CmbFilterPurpose.Location = New Point(206, 196)
        CmbFilterPurpose.Size = New Size(130, 26)
        AddHandler CmbFilterPurpose.SelectedIndexChanged, Sub() RefreshGrid()
        Controls.Add(CmbFilterPurpose)

        BtnDelete.Text = "選択行を削除"
        BtnDelete.Location = New Point(460, 194)
        BtnDelete.Size = New Size(120, 30)
        AddHandler BtnDelete.Click, AddressOf OnDeleteClick
        Controls.Add(BtnDelete)
        BtnUndo.Text = "元に戻す"
        BtnUndo.Location = New Point(588, 194)
        BtnUndo.Size = New Size(100, 30)
        AddHandler BtnUndo.Click, AddressOf OnUndoClick
        Controls.Add(BtnUndo)

        ' ---- 一覧 ----
        Grid.Location = New Point(14, 232)
        Grid.Size = New Size(700, 312)
        Grid.Anchor = AnchorStyles.Top Or AnchorStyles.Bottom Or AnchorStyles.Left
        Grid.ReadOnly = True
        Grid.AllowUserToAddRows = False
        Grid.AllowUserToDeleteRows = False
        Grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect
        Grid.MultiSelect = False
        Grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill
        Grid.RowHeadersVisible = False
        Grid.Columns.Add("YearMonth", "年月")
        Grid.Columns.Add("Service", "サービス名")
        Grid.Columns.Add("Category", "区分")
        Grid.Columns.Add("Purpose", "用途")
        Grid.Columns.Add("Amount", "金額(円)")
        Grid.Columns.Add("Memo", "メモ")
        Grid.Columns("Amount").DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight
        Grid.Columns("Amount").DefaultCellStyle.Format = "#,##0"
        AddHandler Grid.SelectionChanged, AddressOf OnGridSelectionChanged
        Controls.Add(Grid)

        ' ---- 集計 ----
        Dim summaryBox As New GroupBox With {
            .Text = "集計(月別 / 用途別 / 区分別)",
            .Location = New Point(728, 70), .Size = New Size(338, 474),
            .Anchor = AnchorStyles.Top Or AnchorStyles.Bottom Or AnchorStyles.Right}
        Controls.Add(summaryBox)
        TxtSummary.Multiline = True
        TxtSummary.ReadOnly = True
        TxtSummary.ScrollBars = ScrollBars.Vertical
        TxtSummary.Font = New Font("Yu Gothic UI", 10.0F)
        TxtSummary.Location = New Point(10, 24)
        TxtSummary.Size = New Size(318, 438)
        TxtSummary.Anchor = AnchorStyles.Top Or AnchorStyles.Bottom Or AnchorStyles.Left Or AnchorStyles.Right
        summaryBox.Controls.Add(TxtSummary)

        LblStatus.AutoSize = True
        LblStatus.Location = New Point(14, 552)
        LblStatus.Anchor = AnchorStyles.Bottom Or AnchorStyles.Left
        Controls.Add(LblStatus)
    End Sub

    Private Sub AddField(parent As Control, caption As String, field As Control,
                         x As Integer, width As Integer, Optional y As Integer = 24)
        Dim lbl As New Label With {.Text = caption, .AutoSize = True, .Location = New Point(x, y - 2)}
        ' ラベルは入力欄の上に置くため、入力欄は少し下げる
        lbl.Location = New Point(x, y)
        field.Location = New Point(x, y + 18)
        field.Size = New Size(width, 26)
        parent.Controls.Add(lbl)
        parent.Controls.Add(field)
    End Sub

    Protected Overridable Sub LoadFromStore()
        Try
            Entries = LedgerStore.Load(LedgerStore.DefaultLedgerPath())
        Catch ex As Exception
            Entries = New List(Of LedgerEntry)
            MessageBox.Show("台帳ファイルの読み込みに失敗しました。" & vbLf &
                            "ファイル: " & LedgerStore.DefaultLedgerPath() & vbLf & ex.Message,
                            "読み込みエラー", MessageBoxButtons.OK, MessageBoxIcon.Warning)
        End Try
    End Sub

    Protected Sub SaveToStore()
        If DemoMode Then Return
        Try
            LedgerStore.Save(LedgerStore.DefaultLedgerPath(), Entries)
        Catch ex As Exception
            MessageBox.Show("保存に失敗しました。" & vbLf & ex.Message,
                            "保存エラー", MessageBoxButtons.OK, MessageBoxIcon.Warning)
        End Try
    End Sub

    Protected Overridable Sub RefreshAll()
        RefreshFilterChoices()
        RefreshGrid()
        RefreshSummary()
        BtnUndo.Enabled = History.CanUndo
    End Sub

    Private Sub RefreshFilterChoices()
        Dim keepMonth = If(CmbFilterMonth.SelectedItem Is Nothing, "すべての月", CStr(CmbFilterMonth.SelectedItem))
        Dim keepPurpose = If(CmbFilterPurpose.SelectedItem Is Nothing, "すべての用途", CStr(CmbFilterPurpose.SelectedItem))
        CmbFilterMonth.Items.Clear()
        CmbFilterMonth.Items.Add("すべての月")
        For Each r In LedgerEngine.MonthlyTotals(Entries)
            CmbFilterMonth.Items.Add(r.Key)
        Next
        CmbFilterMonth.Text = If(CmbFilterMonth.Items.Contains(keepMonth), keepMonth, "すべての月")
        CmbFilterPurpose.Items.Clear()
        CmbFilterPurpose.Items.Add("すべての用途")
        For Each r In LedgerEngine.PurposeTotals(Entries)
            CmbFilterPurpose.Items.Add(r.Key)
        Next
        CmbFilterPurpose.Text = If(CmbFilterPurpose.Items.Contains(keepPurpose), keepPurpose, "すべての用途")
    End Sub

    Protected Function CurrentFilterMonth() As String
        Dim s = If(CmbFilterMonth.SelectedItem Is Nothing, "", CStr(CmbFilterMonth.SelectedItem))
        Return If(s = "すべての月", "", s)
    End Function

    Protected Function CurrentFilterPurpose() As String
        Dim s = If(CmbFilterPurpose.SelectedItem Is Nothing, "", CStr(CmbFilterPurpose.SelectedItem))
        Return If(s = "すべての用途", "", s)
    End Function

    Protected Overridable Sub RefreshGrid()
        Dim rows = LedgerEngine.Filter(Entries, CurrentFilterMonth(), CurrentFilterPurpose())
        Grid.Rows.Clear()
        For Each e In rows
            Dim idx = Grid.Rows.Add(e.YearMonth, e.Service, e.Category, e.Purpose, e.AmountYen, e.Memo)
            Grid.Rows(idx).Tag = e.Id
        Next
        Dim filteredTotal = LedgerEngine.GrandTotal(rows)
        LblTotal.Text = $"合計 {LedgerEngine.GrandTotal(Entries):#,##0}円" &
                        If(rows.Count <> Entries.Count, $"(表示中 {filteredTotal:#,##0}円 / {rows.Count}件)", $"({Entries.Count}件)")
    End Sub

    Protected Overridable Sub RefreshSummary()
        Dim sb As New System.Text.StringBuilder
        sb.AppendLine("■ 月別合計")
        For Each r In LedgerEngine.MonthlyTotals(Entries)
            sb.AppendLine($"  {r.Key} : {r.TotalYen:#,##0}円 ({r.Count}件)")
        Next
        sb.AppendLine()
        sb.AppendLine("■ 用途別合計")
        For Each r In LedgerEngine.PurposeTotals(Entries)
            sb.AppendLine($"  {r.Key} : {r.TotalYen:#,##0}円 ({r.Count}件)")
        Next
        sb.AppendLine()
        sb.AppendLine("■ 区分別合計")
        For Each r In LedgerEngine.CategoryTotals(Entries)
            sb.AppendLine($"  {r.Key} : {r.TotalYen:#,##0}円 ({r.Count}件)")
        Next
        sb.AppendLine()
        sb.AppendLine("■ サービス別合計")
        For Each r In LedgerEngine.ServiceTotals(Entries)
            sb.AppendLine($"  {r.Key} : {r.TotalYen:#,##0}円 ({r.Count}件)")
        Next
        If Entries.Count = 0 Then
            sb.AppendLine()
            sb.AppendLine("まだ記録がありません。上の欄から追加してください。")
        End If
        TxtSummary.Text = sb.ToString()
    End Sub

    Private Sub OnGridSelectionChanged(sender As Object, e As EventArgs)
        Dim entry = SelectedEntry()
        If entry Is Nothing Then Return
        EditingId = entry.Id
        TxtYearMonth.Text = entry.YearMonth
        TxtService.Text = entry.Service
        CmbCategory.Text = entry.Category
        CmbPurpose.Text = entry.Purpose
        NumAmount.Value = Math.Max(NumAmount.Minimum, Math.Min(NumAmount.Maximum, entry.AmountYen))
        TxtMemo.Text = entry.Memo
        BtnAdd.Text = "更新する"
    End Sub

    Protected Function SelectedEntry() As LedgerEntry
        If Grid.SelectedRows.Count = 0 Then Return Nothing
        Dim id = CStr(Grid.SelectedRows(0).Tag)
        Return Entries.FirstOrDefault(Function(x) x.Id = id)
    End Function

    Private Sub ClearInput()
        EditingId = ""
        TxtService.Text = ""
        TxtMemo.Text = ""
        NumAmount.Value = 0D
        BtnAdd.Text = "追加する"
    End Sub

    Private Sub OnAddClick(sender As Object, e As EventArgs)
        Dim entry As New LedgerEntry With {
            .Id = If(EditingId <> "", EditingId, Guid.NewGuid().ToString("N")),
            .YearMonth = TxtYearMonth.Text.Trim(),
            .Service = TxtService.Text.Trim(),
            .Category = If(CmbCategory.SelectedItem Is Nothing, "その他", CStr(CmbCategory.SelectedItem)),
            .Purpose = CmbPurpose.Text.Trim(),
            .AmountYen = NumAmount.Value,
            .Memo = TxtMemo.Text.Trim()}
        Dim err = LedgerEngine.ValidateEntry(entry)
        If err IsNot Nothing Then
            MessageBox.Show(err, "入力確認", MessageBoxButtons.OK, MessageBoxIcon.Warning)
            Return
        End If
        Dim dup = LedgerEngine.FindDuplicate(Entries, entry)
        If dup IsNot Nothing Then
            Dim ans = MessageBox.Show(
                "同じ年月・サービス・区分・用途・金額の記録が既にあります。" & vbLf &
                dup.ToString() & vbLf & vbLf & "このまま追加しますか?",
                "重複の確認", MessageBoxButtons.YesNo, MessageBoxIcon.Question)
            If ans <> DialogResult.Yes Then Return
        End If
        History.Push(Entries)
        If EditingId <> "" Then
            Dim idx = Entries.FindIndex(Function(x) x.Id = EditingId)
            If idx >= 0 Then Entries(idx) = entry Else Entries.Add(entry)
            LblStatus.Text = "更新しました: " & entry.ToString()
        Else
            Entries.Add(entry)
            LblStatus.Text = "追加しました: " & entry.ToString()
        End If
        SaveToStore()
        ClearInput()
        RefreshAll()
    End Sub

    Private Sub OnDeleteClick(sender As Object, e As EventArgs)
        Dim entry = SelectedEntry()
        If entry Is Nothing Then
            MessageBox.Show("削除する行を選んでください。", "削除", MessageBoxButtons.OK, MessageBoxIcon.Information)
            Return
        End If
        ' 削除前プレビュー + 元に戻す可能
        Dim ans = MessageBox.Show(
            "次の記録を削除します。" & vbLf & vbLf & entry.ToString() & vbLf & vbLf &
            "削除後も「元に戻す」で復元できます。削除しますか?",
            "削除の確認", MessageBoxButtons.YesNo, MessageBoxIcon.Question)
        If ans <> DialogResult.Yes Then Return
        History.Push(Entries)
        Entries.RemoveAll(Function(x) x.Id = entry.Id)
        SaveToStore()
        ClearInput()
        RefreshAll()
        LblStatus.Text = "削除しました(「元に戻す」で復元できます): " & entry.ToString()
    End Sub

    Private Sub OnUndoClick(sender As Object, e As EventArgs)
        Dim prev = History.Undo()
        If prev Is Nothing Then Return
        Entries = prev
        SaveToStore()
        ClearInput()
        RefreshAll()
        LblStatus.Text = "元に戻しました。"
    End Sub
End Class
