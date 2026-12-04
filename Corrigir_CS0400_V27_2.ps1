# Sausage Run 3D - Reparacao offline dos guards OnGUI V27 que geram CS0400.
# Executar com o Unity FECHADO. Este script nunca altera arquivos .meta ou cenas.
param(
    [string]$ProjectRoot = $PSScriptRoot,
    [switch]$DryRun
)
$ErrorActionPreference = 'Stop'

$needle = 'global::SausageRun3D.InGameV27.SRHUDV27.IsActive'
$replacement = 'UnityEngine.GameObject.Find("SR_InGameHUD_V27") != null'

try {
    $root = (Resolve-Path -LiteralPath $ProjectRoot).Path.TrimEnd([char[]]@('\', '/'))
    $assetsPath = Join-Path $root 'Assets'
    if (-not (Test-Path -LiteralPath $assetsPath -PathType Container)) {
        throw "Nao foi encontrada a pasta Assets em $root. Extraia o ZIP na raiz do projeto Unity."
    }
    $projectSettingsPath = Join-Path $root 'ProjectSettings'
    if (-not (Test-Path -LiteralPath $projectSettingsPath -PathType Container)) {
        throw "Nao foi encontrada a pasta ProjectSettings. Confira se '$root' e a raiz do projeto Unity."
    }

    $matches = New-Object 'System.Collections.Generic.List[object]'
    $files = Get-ChildItem -LiteralPath $assetsPath -Recurse -File -Filter '*.cs' -ErrorAction Stop
    foreach ($file in $files) {
        $content = [System.IO.File]::ReadAllText($file.FullName)
        if ($content.Contains($needle)) {
            [void]$matches.Add([pscustomobject]@{ Path = $file.FullName; Source = $content })
        }
    }

    Write-Host "Scripts C# examinados: $($files.Count)"
    Write-Host "Scripts com referencia V27 incompatível: $($matches.Count)"
    foreach ($item in $matches) { Write-Host "  - $($item.Path.Substring($root.Length + 1))" }

    if ($matches.Count -eq 0) {
        Write-Host "Nao ha referencias incompatíveis. Nada foi alterado."
        exit 0
    }
    if ($DryRun) {
        Write-Host "Simulacao concluida. Execute sem -DryRun para corrigir."
        exit 0
    }

    $stamp = Get-Date -Format 'yyyyMMdd_HHmmss'
    $backupRoot = Join-Path $root "Backup_CS0400_V27_2_$stamp"
    [System.IO.Directory]::CreateDirectory($backupRoot) | Out-Null
    $log = New-Object System.Collections.Generic.List[string]
    $utf8NoBom = New-Object System.Text.UTF8Encoding($false)

    foreach ($item in $matches) {
        $relative = $item.Path.Substring($root.Length + 1)
        $backup = Join-Path $backupRoot ($relative + '.txt')
        $parent = Split-Path -Parent $backup
        [System.IO.Directory]::CreateDirectory($parent) | Out-Null
        [System.IO.File]::Copy($item.Path, $backup, $false)

        # So troca a referencia gerada pela migracao V27, sem mexer na logica dos guardas de camera.
        $fixed = $item.Source.Replace($needle, $replacement)
        [System.IO.File]::WriteAllText($item.Path, $fixed, $utf8NoBom)
        if ([System.IO.File]::ReadAllText($item.Path).Contains($needle)) {
            throw "Referencia persistiu apos gravar: $relative"
        }
        $entry = "CORRIGIDO: $relative | backup: $backup"
        $log.Add($entry)
        Write-Host $entry
    }

    $log.Add("Backup: $backupRoot")
    $log.Add('Nao alterou arquivos .meta, Scene ou demais rotinas da camera.')
    [System.IO.File]::WriteAllLines((Join-Path $backupRoot 'RELATORIO.txt'), $log, $utf8NoBom)
    Write-Host 'Correcoes aplicadas. Reabra o Unity e aguarde a recompilacao.'
}
catch {
    Write-Error ("FALHA: " + $_.Exception.Message)
    exit 1
}
