Imports System.IO
Imports System.Text

''' <summary>
''' 自動検証(--selftest)。ダミーデータのみを使い、実データ・外部送信には触れない。
''' 全合格で終了コード0、失敗があれば1。結果は selftest-report.txt にも書く。
''' </summary>
Public Module SelfTestRunner

    Private _pass As Integer = 0
    Private _fail As Integer = 0
    Private ReadOnly _log As New StringBuilder

    Public Function Run(outputDir As String) As Integer
        _pass = 0 : _fail = 0 : _log.Clear()
        Directory.CreateDirectory(outputDir)

        Dim dummy = LedgerEngine.DummyData()

        ' --- 年月検証 ---
        Check("年月 2026-12 は正しい", LedgerEngine.IsValidYearMonth("2026-12"))
        Check("年月 2026-13 は不正", Not LedgerEngine.IsValidYearMonth("2026-13"))
        Check("年月 2026/12 は不正(形式)", Not LedgerEngine.IsValidYearMonth("2026/12"))
        Check("年月 空は不正", Not LedgerEngine.IsValidYearMonth(""))
        Check("日付から年月抽出", LedgerEngine.NormalizeYearMonth("2026/11/05") = "2026-11")
        Check("年月そのまま", LedgerEngine.NormalizeYearMonth("2026-11") = "2026-11")

        ' --- 金額パース ---
        Dim v As Decimal
        Check("金額 1,980", LedgerEngine.TryParseYen("1,980", v) AndAlso v = 1980D)
        Check("金額 ¥980円", LedgerEngine.TryParseYen("¥980円", v) AndAlso v = 980D)
        Check("金額 -500(返金)", LedgerEngine.TryParseYen("-500", v) AndAlso v = -500D)
        Check("金額 文字は失敗", Not LedgerEngine.TryParseYen("abc", v))

        ' --- 入力検証 ---
        Check("正常な行は検証OK", LedgerEngine.ValidateEntry(dummy(0)) Is Nothing)
        Dim bad = dummy(0).Clone() : bad.Service = ""
        Check("サービス空はエラー", LedgerEngine.ValidateEntry(bad) IsNot Nothing)
        bad = dummy(0).Clone() : bad.AmountYen = 0D
        Check("金額0はエラー", LedgerEngine.ValidateEntry(bad) IsNot Nothing)
        bad = dummy(0).Clone() : bad.Category = "不明"
        Check("区分不正はエラー", LedgerEngine.ValidateEntry(bad) IsNot Nothing)
        bad = dummy(0).Clone() : bad.Purpose = " "
        Check("用途空はエラー", LedgerEngine.ValidateEntry(bad) IsNot Nothing)

        ' --- 集計(ダミーの期待値) ---
        ' 10月:1000+2000+500=3500 / 11月:1000+2000+800=3800 / 12月:1000+3000+1200=5200 / 合計12500
        Check("合計 12500円", LedgerEngine.GrandTotal(dummy) = 12500D)
        Dim monthly = LedgerEngine.MonthlyTotals(dummy)
        Check("月別は3か月", monthly.Count = 3)
        Check("月別 2026-10 = 3500", monthly(0).Key = "2026-10" AndAlso monthly(0).TotalYen = 3500D)
        Check("月別 2026-12 = 5200", monthly(2).Key = "2026-12" AndAlso monthly(2).TotalYen = 5200D)
        Dim purpose = LedgerEngine.PurposeTotals(dummy)
        ' 動画制作:2000+2000+3000=7000 / 調べもの:3000 / 開発:500+800+1200=2500
        Check("用途別 先頭は動画制作7000", purpose(0).Key = "動画制作" AndAlso purpose(0).TotalYen = 7000D)
        Check("用途別 開発2500", purpose.First(Function(r) r.Key = "開発").TotalYen = 2500D)
        Dim cat = LedgerEngine.CategoryTotals(dummy)
        Check("区分別 サブスク10000", cat.First(Function(r) r.Key = "サブスク").TotalYen = 10000D)
        Check("区分別 API2500", cat.First(Function(r) r.Key = "API").TotalYen = 2500D)
        Check("当月合計 MonthTotal", LedgerEngine.MonthTotal(dummy, "2026-11") = 3800D)

        ' --- 絞り込み・重複 ---
        Check("絞り込み 月", LedgerEngine.Filter(dummy, "2026-12").Count = 3)
        Check("絞り込み 用途", LedgerEngine.Filter(dummy, "", "開発").Count = 3)
        Check("絞り込み 区分", LedgerEngine.Filter(dummy, "", "", "API").Count = 3)
        Check("絞り込み キーワード", LedgerEngine.Filter(dummy, "", "", "", "画像").Count = 2)
        Dim dupCandidate = dummy(0).Clone() : dupCandidate.Id = "another"
        Check("重複検出", LedgerEngine.FindDuplicate(dummy, dupCandidate) IsNot Nothing)
        dupCandidate.AmountYen = 9999D
        Check("金額違いは重複でない", LedgerEngine.FindDuplicate(dummy, dupCandidate) Is Nothing)

        ' --- 保存・読み込み(ダミーファイルのみ) ---
        Dim ledgerPath = Path.Combine(outputDir, "dummy-ledger.json")
        LedgerStore.Save(ledgerPath, dummy)
        Dim loaded = LedgerStore.Load(ledgerPath)
        Check("保存→読み込み 件数一致", loaded.Count = dummy.Count)
        Check("保存→読み込み 合計一致", LedgerEngine.GrandTotal(loaded) = 12500D)
        Check("日本語がそのまま保存される",
              File.ReadAllText(ledgerPath, Encoding.UTF8).Contains("サンプルAIチャット"))
        LedgerStore.Save(ledgerPath, loaded)
        Check("上書き時に .bak ができる", File.Exists(ledgerPath & ".bak"))
        Check("存在しないファイルは空台帳",
              LedgerStore.Load(Path.Combine(outputDir, "no-such.json")).Count = 0)

        ' --- 元に戻す ---
        Dim history As New LedgerHistory
        history.Push(dummy)
        Dim afterDelete = dummy.Where(Function(e) e.Id <> dummy(0).Id).ToList()
        Check("削除後は8件", afterDelete.Count = 8)
        Dim restored = history.Undo()
        Check("元に戻すで9件に復元", restored IsNot Nothing AndAlso restored.Count = 9)
        Check("履歴が空ならNothing", history.Undo() Is Nothing)

        ' --- 空データでも落ちない ---
        Check("空の月別集計", LedgerEngine.MonthlyTotals(New List(Of LedgerEntry)).Count = 0)
        Check("空の合計は0", LedgerEngine.GrandTotal(New List(Of LedgerEntry)) = 0D)

        Dim summary = $"selftest: {_pass} passed, {_fail} failed"
        _log.AppendLine(summary)
        File.WriteAllText(Path.Combine(outputDir, "selftest-report.txt"),
                          _log.ToString(), New UTF8Encoding(False))
        Console.WriteLine(_log.ToString())
        Return If(_fail = 0, 0, 1)
    End Function

    Private Sub Check(name As String, ok As Boolean)
        If ok Then
            _pass += 1
            _log.AppendLine("[OK] " & name)
        Else
            _fail += 1
            _log.AppendLine("[NG] " & name)
        End If
    End Sub
End Module
