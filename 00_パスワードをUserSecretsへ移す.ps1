#Requires -Version 5.1
# Run from the project folder. Never prints credential values.
$ErrorActionPreference = 'Stop'

try {
    $projectDir = Split-Path -Parent $MyInvocation.MyCommand.Path
    $projectFile = Join-Path $projectDir 'ClinicReservationSystem.csproj'
    if (-not (Test-Path -LiteralPath $projectFile)) {
        throw 'ClinicReservationSystem.csproj が見つかりません。スクリプトをプロジェクト直下に置いてください。'
    }

    [xml]$projectXml = Get-Content -LiteralPath $projectFile -Raw -Encoding UTF8
    $secretIds = @($projectXml.Project.PropertyGroup | ForEach-Object { $_.UserSecretsId } |
        Where-Object { -not [string]::IsNullOrWhiteSpace($_) })
    if ($secretIds.Count -ne 1) {
        throw 'UserSecretsId がプロジェクト内で特定できません。ClinicReservationSystem.csproj を確認してください。'
    }
    $secretId = [string]$secretIds[0]
    if ($secretId -match '[\\/]') {
        throw 'UserSecretsId に無効な文字があります。'
    }

    $appData = [Environment]::GetFolderPath('ApplicationData')
    if ([string]::IsNullOrWhiteSpace($appData)) { throw 'WindowsのAppDataフォルダが見つかりません。' }
    $secretFile = Join-Path (Join-Path (Join-Path $appData 'Microsoft\UserSecrets') $secretId) 'secrets.json'
    if (Test-Path -LiteralPath $secretFile) {
        $secrets = Get-Content -LiteralPath $secretFile -Raw -Encoding UTF8 | ConvertFrom-Json
    } else {
        $secrets = [pscustomobject]@{}
    }
    if ($null -eq $secrets) { $secrets = [pscustomobject]@{} }

    function Get-SecretValue {
        param([object]$Root, [string]$Path)
        $flat = $Root.PSObject.Properties[$Path]
        if ($null -ne $flat) { return $flat.Value }
        $node = $Root
        foreach ($part in $Path.Split(':')) {
            if ($null -eq $node -or $node -isnot [pscustomobject]) { return $null }
            $property = $node.PSObject.Properties[$part]
            if ($null -eq $property) { return $null }
            $node = $property.Value
        }
        return $node
    }

    function Set-SecretValue {
        param([object]$Root, [string]$Path, [object]$Value)
        $flat = $Root.PSObject.Properties[$Path]
        if ($null -ne $flat) { $flat.Value = $Value; return }

        $parts = $Path.Split(':')
        $node = $Root
        for ($i = 0; $i -lt $parts.Length - 1; $i++) {
            $part = $parts[$i]
            $property = $node.PSObject.Properties[$part]
            if ($null -eq $property) {
                # A flat colon key is accepted by ASP.NET Core and avoids changing existing structures.
                $Root | Add-Member -NotePropertyName $Path -NotePropertyValue $Value
                return
            }
            if ($property.Value -isnot [pscustomobject]) {
                throw "User Secrets に競合する設定キーがあります: $Path"
            }
            $node = $property.Value
        }
        $last = $parts[$parts.Length - 1]
        $target = $node.PSObject.Properties[$last]
        if ($null -eq $target) { $node | Add-Member -NotePropertyName $last -NotePropertyValue $Value }
        else { $target.Value = $Value }
    }

    $script:countMoved = 0
    $script:secretsModified = $false
    function Move-PrivateValues {
        param([object]$Node, [string]$Prefix)
        foreach ($property in @($Node.PSObject.Properties)) {
            $path = if ($Prefix) { "$Prefix`:$($property.Name)" } else { $property.Name }
            if ($property.Value -is [pscustomobject]) {
                Move-PrivateValues -Node $property.Value -Prefix $path
                continue
            }
            $isConnection = ($path -match '(?i)^ConnectionStrings:')
            $isSecret = ($property.Name -match '(?i)(Password|Secret|Token|ApiKey|PrivateKey)$')
            if (-not $isConnection -and -not $isSecret) { continue }
            $value = $property.Value
            if ($null -eq $value -or [string]::IsNullOrWhiteSpace([string]$value)) { continue }
            $existing = Get-SecretValue -Root $secrets -Path $path
            if ($null -eq $existing -or [string]::IsNullOrWhiteSpace([string]$existing)) {
                Set-SecretValue -Root $secrets -Path $path -Value $value
                $script:secretsModified = $true
            }
            $property.Value = ''
            $script:countMoved++
        }
    }

    # Development overrides base settings. Move its values first if the secrets file is empty.
    $configNames = @('appsettings.Development.json', 'appsettings.json')
    $updates = @()
    foreach ($name in $configNames) {
        $file = Join-Path $projectDir $name
        if (-not (Test-Path -LiteralPath $file)) { continue }
        $content = Get-Content -LiteralPath $file -Raw -Encoding UTF8
        $data = $content | ConvertFrom-Json
        if ($null -eq $data -or $data -isnot [pscustomobject]) {
            throw "JSON設定ファイルの形式が不正です: $name"
        }
        $previousCount = $script:countMoved
        Move-PrivateValues -Node $data -Prefix ''
        if ($script:countMoved -gt $previousCount) {
            $updates += [pscustomobject]@{ File = $file; Name = $name; Data = $data }
        }
    }

    if ($updates.Count -eq 0) {
        Write-Host '機密値の移動は不要でした。appsettings.json の接続情報は元から空欄、または該当項目がありません。'
        Write-Host 'アプリの接続情報がUser Secretsに設定されているか確認してください。'
        exit 0
    }

    # Back up all original config files before editing them; backups retain secrets.
    $suffix = Get-Date -Format 'yyyyMMdd_HHmmss_fff'
    foreach ($item in $updates) {
        $backup = "$($item.File).$suffix.settings-backup"
        Copy-Item -LiteralPath $item.File -Destination $backup -ErrorAction Stop
    }

    $utf8NoBom = New-Object System.Text.UTF8Encoding($false)
    if ($script:secretsModified) {
        $secretDir = Split-Path -Parent $secretFile
        [void][System.IO.Directory]::CreateDirectory($secretDir)
        $secretJson = ConvertTo-Json -InputObject $secrets -Depth 80
        $tempSecrets = "$secretFile.tmp"
        [System.IO.File]::WriteAllText($tempSecrets, $secretJson + [Environment]::NewLine, $utf8NoBom)
        Move-Item -LiteralPath $tempSecrets -Destination $secretFile -Force
    }

    foreach ($item in $updates) {
        $cleanJson = ConvertTo-Json -InputObject $item.Data -Depth 80
        $tempFile = "$($item.File).tmp"
        [System.IO.File]::WriteAllText($tempFile, $cleanJson + [Environment]::NewLine, $utf8NoBom)
        Move-Item -LiteralPath $tempFile -Destination $item.File -Force
        Write-Host "機密値を取り除きました: $($item.Name)"
    }
    Write-Host "完了: $($script:countMoved) 件の設定値をソースファイルから除外しました。"
    Write-Host '元の値はUser Secretsまたは既存のローカル秘密設定にあります。パスワードは表示していません。'
    Write-Host 'バックアップ(*.settings-backup)に元のパスワードが残ります。GitHubに追加しないでください。'
    Write-Host 'Visual Studioで再起動してDB接続を確認してください。'
}
catch {
    Write-Error "設定の移動を完了できませんでした: $($_.Exception.Message)"
    exit 1
}
