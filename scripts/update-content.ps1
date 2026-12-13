<#
.SYNOPSIS
    RingFeed içeriğini (şampiyonlar, kadro, güç sıralaması, etkinlikler, haberler) çalışan API'ye işler.

.DESCRIPTION
    İçerik scripts/content/ altındaki JSON dosyasından okunur. Önce -DryRun ile ne yapılacağını gör,
    sonra parametresiz çalıştır. Betik tekrar çalıştırılabilir:
      - Şampiyonlar ve güç sıralaması dosyadakiyle birebir değiştirilir (zaten aynıysa dokunulmaz).
      - Kadroya yalnızca eksik isimler eklenir, "remove" listesindekiler çıkarılır.
      - Aynı başlıklı haber ve aynı adlı etkinlik ikinci kez eklenmez.
    Windows PowerShell 5.1 ve PowerShell 7 ile çalışır.

.EXAMPLE
    powershell -ExecutionPolicy Bypass -File .\scripts\update-content.ps1 -DryRun

.EXAMPLE
    powershell -ExecutionPolicy Bypass -File .\scripts\update-content.ps1
#>
[CmdletBinding()]
param(
    [string]$ApiBase = 'http://localhost:5292/api',
    [string]$ContentFile = '',
    [string]$Username = 'admin',
    [switch]$DryRun
)

$ErrorActionPreference = 'Stop'
# Windows PowerShell 5.1'de $PSScriptRoot, -File ile çalıştırılınca param() varsayılanlarında boş gelir;
# bu yüzden varsayılan içerik dosyası burada hesaplanır.
if (-not $ContentFile) {
    $scriptDir = if ($PSScriptRoot) { $PSScriptRoot } else { Split-Path -Parent $MyInvocation.MyCommand.Path }
    $ContentFile = Join-Path $scriptDir 'content\2026-12.json'
}
# Windows PowerShell 5.1'de ConvertTo-Json bazı dizileri {"value":[...],"Count":n} olarak yazar; bilinen çözüm.
Remove-TypeData System.Array -ErrorAction SilentlyContinue

$script:Headers = @{}
$script:Failures = 0
$script:Changes = 0

function Invoke-Api {
    param([string]$Method, [string]$Path, $Body = $null)

    if ($Method -ne 'GET') {
        $script:Changes++
        if ($DryRun) { return $null }
    }
    $params = @{ Method = $Method; Uri = "$ApiBase$Path"; Headers = $script:Headers; UseBasicParsing = $true }
    if ($null -ne $Body) {
        $json = ConvertTo-Json -InputObject $Body -Depth 6 -Compress
        $params.Body = [System.Text.Encoding]::UTF8.GetBytes($json)   # Türkçe karakterler için açıkça UTF-8
        $params.ContentType = 'application/json; charset=utf-8'
    }
    try {
        return Invoke-RestMethod @params
    }
    catch {
        $detail = if ($_.ErrorDetails -and $_.ErrorDetails.Message) { $_.ErrorDetails.Message } else { $_.Exception.Message }
        Write-Warning "$Method $Path başarısız: $detail"
        $script:Failures++
        return $null
    }
}

function Write-Step([string]$Text) { Write-Host "`n$Text" -ForegroundColor Cyan }

# ------------------------------------------------------------
# 0. Hazırlık: içerik dosyası, mevcut veri, şirket eşleşmesi
# ------------------------------------------------------------
if (-not (Test-Path -LiteralPath $ContentFile)) { throw "İçerik dosyası bulunamadı: $ContentFile" }
$content = Get-Content -LiteralPath $ContentFile -Raw -Encoding UTF8 | ConvertFrom-Json

Write-Host "RingFeed içerik güncellemesi ($($content.asOf))" -ForegroundColor Green
Write-Host "API: $ApiBase"
if ($DryRun) { Write-Host 'DENEME MODU: hiçbir şey değiştirilmeyecek, yalnızca plan gösterilecek.' -ForegroundColor Yellow }

$data = Invoke-Api -Method GET -Path '/data'
if (-not $data) { throw "API'ye ulaşılamadı ($ApiBase). API çalışıyor mu?" }

$companies = @{}   # PowerShell hashtable'ları büyük/küçük harf duyarsızdır
foreach ($c in $data.companies) { $companies[$c.name] = $c }

$usedCompanies = @($content.champions.PSObject.Properties.Name) + @($content.roster.PSObject.Properties.Name) +
                 @($content.powerRankings | ForEach-Object { $_.company }) + @($content.news | ForEach-Object { $_.company })
$missing = @($usedCompanies | Sort-Object -Unique | Where-Object { -not $companies.ContainsKey($_) })
if ($missing.Count -gt 0) { throw "Veritabanında olmayan şirket(ler): $($missing -join ', ')" }

if (-not $DryRun) {
    $secure = Read-Host "'$Username' kullanıcısının şifresi" -AsSecureString
    $bstr = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($secure)
    try { $plain = [Runtime.InteropServices.Marshal]::PtrToStringBSTR($bstr) }
    finally { [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($bstr) }

    $login = Invoke-Api -Method POST -Path '/auth/login' -Body ([ordered]@{ username = $Username; password = $plain })
    $plain = $null
    $script:Changes--   # giriş bir içerik değişikliği değil
    if (-not $login) { throw 'Giriş başarısız. Kullanıcı adı ve şifreyi kontrol et.' }
    $script:Headers = @{ Authorization = "Bearer $($login.accessToken)" }
    Write-Host 'Giriş yapıldı.' -ForegroundColor Green
}

# ------------------------------------------------------------
# 1. Şampiyonlar: şirket bazında dosyadaki listeyle değiştir
# ------------------------------------------------------------
Write-Step '[1/5] Şampiyonlar'
foreach ($entry in $content.champions.PSObject.Properties) {
    $company = $companies[$entry.Name]
    $old = @($company.champions)
    $new = @($entry.Value)

    $oldKey = ($old | ForEach-Object { "$($_.title)|$($_.holder)" }) -join "`n"
    $newKey = ($new | ForEach-Object { "$($_.title)|$($_.holder)" }) -join "`n"
    if ($oldKey -eq $newKey) { Write-Host "  $($company.name): zaten güncel"; continue }

    Write-Host "  $($company.name): $($old.Count) kayıt yerine $($new.Count) kayıt"
    foreach ($ch in $old) { [void](Invoke-Api -Method DELETE -Path "/data/champion/$($ch.id)") }
    foreach ($ch in $new) {
        [void](Invoke-Api -Method POST -Path '/data/champion' -Body ([ordered]@{
            companyId = $company.id; title = $ch.title; holder = $ch.holder }))
    }
}

# ------------------------------------------------------------
# 2. Kadro: eksikleri ekle, listelenenleri çıkar
# ------------------------------------------------------------
Write-Step '[2/5] Kadro'
foreach ($entry in $content.roster.PSObject.Properties) {
    $company = $companies[$entry.Name]
    $current = @($company.roster)

    foreach ($name in @($entry.Value.remove)) {
        foreach ($member in @($current | Where-Object { $_.name -eq $name })) {
            Write-Host "  $($company.name): - $name"
            [void](Invoke-Api -Method DELETE -Path "/data/roster/$($member.id)")
        }
    }

    $existing = @($current | ForEach-Object { $_.name })
    [string[]]$toAdd = @(@($entry.Value.add) | Where-Object { $existing -notcontains $_ })
    if ($toAdd.Count -gt 0) {
        Write-Host "  $($company.name): + $($toAdd -join ', ')"
        [void](Invoke-Api -Method POST -Path '/data/roster' -Body ([ordered]@{ companyId = $company.id; names = $toAdd }))
    }
}

# ------------------------------------------------------------
# 3. Güç sıralaması: tamamen dosyadakiyle değiştir
# ------------------------------------------------------------
Write-Step '[3/5] Güç sıralaması'
$rankKey = { param($r, $companyId) "$($r.category)|$($r.rank)|$($r.previousRank)|$($r.name)|$companyId" }
$oldKey = (@($data.powerRankings) | Sort-Object category, rank | ForEach-Object { & $rankKey $_ $_.companyId }) -join "`n"
$newKey = (@($content.powerRankings) | Sort-Object category, rank | ForEach-Object { & $rankKey $_ $companies[$_.company].id }) -join "`n"
if ($oldKey -eq $newKey) {
    Write-Host '  zaten güncel'
}
else {
    Write-Host "  $(@($data.powerRankings).Count) kayıt yerine $(@($content.powerRankings).Count) kayıt"
    foreach ($r in @($data.powerRankings)) { [void](Invoke-Api -Method DELETE -Path "/data/ranking/$($r.id)") }
    foreach ($r in @($content.powerRankings)) {
        [void](Invoke-Api -Method POST -Path '/data/ranking' -Body ([ordered]@{
            rank = $r.rank; previousRank = $r.previousRank; name = $r.name
            companyId = $companies[$r.company].id; category = $r.category }))
    }
}

# ------------------------------------------------------------
# 4. Etkinlikler: aynı adlı yoksa ekle
# ------------------------------------------------------------
Write-Step '[4/5] Etkinlikler'
$eventNames = @($data.events | ForEach-Object { $_.name })
foreach ($ev in @($content.events)) {
    if ($eventNames -contains $ev.name) { Write-Host "  zaten var: $($ev.name)"; continue }
    Write-Host "  + $($ev.name) ($($ev.startsAt))"
    [void](Invoke-Api -Method POST -Path '/data/event' -Body ([ordered]@{ name = $ev.name; startsAt = $ev.startsAt }))
}

# ------------------------------------------------------------
# 5. Haberler: aynı başlıklı yoksa ekle (dosya sırası = eskiden yeniye)
# ------------------------------------------------------------
Write-Step '[5/5] Haberler'
$headlines = @($data.news | ForEach-Object { $_.headline })
foreach ($n in @($content.news)) {
    if ($headlines -contains $n.headline) { Write-Host "  zaten var: $($n.headline)"; continue }
    Write-Host "  + [$($n.company)] $($n.headline)"
    [void](Invoke-Api -Method POST -Path '/data/news' -Body ([ordered]@{
        companyId = $companies[$n.company].id; category = $n.category; date = $n.date
        headline = $n.headline; content = $n.content }))
}

# ------------------------------------------------------------
Write-Host ''
if ($DryRun) {
    Write-Host "Deneme bitti: $($script:Changes) istek yapılacak. Uygulamak için -DryRun olmadan çalıştır." -ForegroundColor Yellow
}
elseif ($script:Failures -gt 0) {
    Write-Host "$($script:Failures) istek başarısız oldu (yukarıdaki uyarılara bak). Betiği yeniden çalıştırmak güvenli." -ForegroundColor Red
    exit 1
}
else {
    Write-Host "Tamamlandı: $($script:Changes) değişiklik uygulandı. Siteyi yenileyip kontrol et." -ForegroundColor Green
}
