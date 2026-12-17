# AI利用コスト台帳 (無料版) publish手順
# 実行後、Inno Setupで Installer\ の .iss をコンパイルするとインストーラーができる。
$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot

Push-Location $root
try {
    dotnet publish AiCostLedger.vbproj -c Release -r win-x64 --self-contained false `
        -p:PublishSingleFile=false -o publish
    if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed" }
    Get-ChildItem publish -Filter *.pdb -Recurse | Remove-Item -Force

    $proc = Start-Process -FilePath ".\publish\AiCostLedger.exe" `
        -ArgumentList "--selftest", "selftest-output" -Wait -PassThru
    if ($proc.ExitCode -ne 0) { throw "selftest failed" }

    Write-Host "publish完了: $root\publish"
    Write-Host "次に Inno Setup で Installer の .iss をコンパイルしてください。"
}
finally {
    Pop-Location
}
