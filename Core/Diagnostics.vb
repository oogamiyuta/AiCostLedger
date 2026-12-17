Imports System.IO

Public Module Diagnostics
    ''' <summary>クラッシュログを一時フォルダへ保存し、そのパスを返す。失敗時は空文字。</summary>
    Public Function SaveCrashLog(ex As Exception) As String
        Try
            Dim dir = Path.Combine(Path.GetTempPath(), Edition.DataFolderName)
            Directory.CreateDirectory(dir)
            Dim logPath = Path.Combine(dir, "crash-" & DateTime.Now.ToString("yyyyMMdd-HHmmss") & ".log")
            File.WriteAllText(logPath, ex.ToString())
            Return logPath
        Catch
            Return ""
        End Try
    End Function
End Module
