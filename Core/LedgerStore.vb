Imports System.IO
Imports System.Text
Imports System.Text.Json

''' <summary>
''' 台帳の保存・読み込み(JSON、.NET標準のSystem.Text.Jsonのみ)。
''' 保存先は %AppData%\AiCostLedger\ledger.json。
''' 上書き前に .bak へ退避し、一時ファイル経由で置き換える。
''' APIキー等の秘密情報は扱わない(金額とメモのみ)。
''' </summary>
Public Module LedgerStore

    Public Function DefaultDataDir() As String
        Return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                            Edition.DataFolderName)
    End Function

    Public Function DefaultLedgerPath() As String
        Return Path.Combine(DefaultDataDir(), "ledger.json")
    End Function

    Private ReadOnly JsonOptions As New JsonSerializerOptions With {
        .WriteIndented = True,
        .Encoder = Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    }

    Public Function Serialize(entries As IEnumerable(Of LedgerEntry)) As String
        Return JsonSerializer.Serialize(entries.ToList(), JsonOptions)
    End Function

    Public Function Deserialize(json As String) As List(Of LedgerEntry)
        If String.IsNullOrWhiteSpace(json) Then Return New List(Of LedgerEntry)
        Dim list = JsonSerializer.Deserialize(Of List(Of LedgerEntry))(json, JsonOptions)
        If list Is Nothing Then Return New List(Of LedgerEntry)
        For Each e In list
            If String.IsNullOrEmpty(e.Id) Then e.Id = Guid.NewGuid().ToString("N")
            If e.Service Is Nothing Then e.Service = ""
            If e.Category Is Nothing Then e.Category = "その他"
            If e.Purpose Is Nothing Then e.Purpose = ""
            If e.Memo Is Nothing Then e.Memo = ""
            If e.YearMonth Is Nothing Then e.YearMonth = ""
        Next
        Return list
    End Function

    ''' <summary>ファイルがなければ空の台帳を返す。壊れている場合は例外を投げる(呼び出し側で案内)。</summary>
    Public Function Load(path As String) As List(Of LedgerEntry)
        If Not File.Exists(path) Then Return New List(Of LedgerEntry)
        Return Deserialize(File.ReadAllText(path, Encoding.UTF8))
    End Function

    ''' <summary>保存する。既存ファイルは .bak に退避してから置き換える。</summary>
    Public Sub Save(path As String, entries As IEnumerable(Of LedgerEntry))
        Dim dir = IO.Path.GetDirectoryName(IO.Path.GetFullPath(path))
        Directory.CreateDirectory(dir)
        Dim tmp = path & ".tmp"
        File.WriteAllText(tmp, Serialize(entries), New UTF8Encoding(False))
        If File.Exists(path) Then
            File.Copy(path, path & ".bak", True)
        End If
        File.Move(tmp, path, True)
    End Sub
End Module
