param(
    [Parameter(Mandatory = $true)]
    [ValidatePattern('^\d+\.\d+\.\d+\.\d+$')]
    [string]$Version
)

$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot

$kitBin = Join-Path ${env:ProgramFiles(x86)} 'Windows Kits\10\bin'
$sdk = Get-ChildItem $kitBin -Directory |
    Where-Object { Test-Path (Join-Path $_.FullName 'x64\makeappx.exe') } |
    Sort-Object { [version]$_.Name } -Descending |
    Select-Object -First 1
if (!$sdk) {
    throw 'Windows SDK MakeAppx and SignTool are required'
}

$makeAppx = Join-Path $sdk.FullName 'x64\makeappx.exe'
$signTool = Join-Path $sdk.FullName 'x64\signtool.exe'
$stage = Join-Path $PSScriptRoot 'bin\msix'
$assets = Join-Path $stage 'Assets'
$output = Join-Path $PSScriptRoot 'bin'
$msix = Join-Path $output 'HelloPC.msix'
$cerPath = Join-Path $output 'HelloPC-test.cer'
$pfxPath = Join-Path $output 'HelloPC-test.pfx'
$publisher = 'CN=Avijit303.HelloPC'

if (Test-Path $stage) {
    Remove-Item $stage -Recurse -Force
}
New-Item $assets -ItemType Directory -Force | Out-Null
Copy-Item (Join-Path $output 'HelloPC.exe') $stage
Copy-Item (Join-Path $PSScriptRoot 'commands.txt') $stage

Add-Type -AssemblyName System.Drawing
function New-PackageLogo([string]$Path, [int]$Width, [int]$Height) {
    $bitmap = [System.Drawing.Bitmap]::new($Width, $Height)
    $graphics = [System.Drawing.Graphics]::FromImage($bitmap)
    $side = [Math]::Min($Width, $Height)
    $margin = [int]($side * 0.18)
    $pen = [System.Drawing.Pen]::new([System.Drawing.Color]::FromArgb(76, 201, 240), [single]($side * 0.08))
    try {
        $graphics.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
        $graphics.Clear([System.Drawing.Color]::FromArgb(23, 32, 51))
        $graphics.DrawEllipse($pen, [int](($Width - $side) / 2 + $margin), [int](($Height - $side) / 2 + $margin), $side - 2 * $margin, $side - 2 * $margin)
        $bitmap.Save($Path, [System.Drawing.Imaging.ImageFormat]::Png)
    }
    finally {
        $pen.Dispose()
        $graphics.Dispose()
        $bitmap.Dispose()
    }
}

New-PackageLogo (Join-Path $assets 'StoreLogo.png') 50 50
New-PackageLogo (Join-Path $assets 'Square44x44Logo.png') 44 44
New-PackageLogo (Join-Path $assets 'Square150x150Logo.png') 150 150
New-PackageLogo (Join-Path $assets 'Wide310x150Logo.png') 310 150

$manifest = @"
<?xml version="1.0" encoding="utf-8"?>
<Package xmlns="http://schemas.microsoft.com/appx/manifest/foundation/windows10"
         xmlns:uap="http://schemas.microsoft.com/appx/manifest/uap/windows10"
         xmlns:rescap="http://schemas.microsoft.com/appx/manifest/foundation/windows10/restrictedcapabilities"
         IgnorableNamespaces="uap rescap">
  <Identity Name="Avijit303.HelloPC" Publisher="$publisher" Version="$Version" ProcessorArchitecture="x64" />
  <Properties>
    <DisplayName>Hello PC</DisplayName>
    <PublisherDisplayName>Avijit303</PublisherDisplayName>
    <Logo>Assets\StoreLogo.png</Logo>
  </Properties>
  <Dependencies>
    <TargetDeviceFamily Name="Windows.Desktop" MinVersion="10.0.17763.0" MaxVersionTested="10.0.22621.0" />
  </Dependencies>
  <Resources>
    <Resource Language="en-us" />
  </Resources>
  <Applications>
    <Application Id="HelloPC" Executable="HelloPC.exe" EntryPoint="Windows.FullTrustApplication">
      <uap:VisualElements DisplayName="Hello PC" Description="Voice commands for your Windows desktop"
                          BackgroundColor="#172033" Square44x44Logo="Assets\Square44x44Logo.png"
                          Square150x150Logo="Assets\Square150x150Logo.png">
        <uap:DefaultTile Wide310x150Logo="Assets\Wide310x150Logo.png" />
      </uap:VisualElements>
    </Application>
  </Applications>
  <Capabilities>
    <rescap:Capability Name="runFullTrust" />
  </Capabilities>
</Package>
"@
$manifestPath = Join-Path $stage 'AppxManifest.xml'
Set-Content -Path $manifestPath -Value $manifest -Encoding UTF8

if (Test-Path $msix) {
    Remove-Item $msix -Force
}
if (Test-Path $cerPath) {
    Remove-Item $cerPath -Force
}
& $makeAppx pack /d $stage /p $msix /o
if ($LASTEXITCODE) {
    throw 'MakeAppx failed'
}

$certificate = New-SelfSignedCertificate -Type Custom -Subject $publisher -KeyUsage DigitalSignature `
    -KeyAlgorithm RSA -KeyLength 2048 -KeyExportPolicy Exportable -Provider 'Microsoft Enhanced RSA and AES Cryptographic Provider' `
    -KeySpec Signature -CertStoreLocation Cert:\CurrentUser\My `
    -NotAfter (Get-Date).AddYears(2) -TextExtension @('2.5.29.37={text}1.3.6.1.5.5.7.3.3')
Write-Host 'Created package signing certificate'
$plainPassword = [guid]::NewGuid().ToString()
$password = ConvertTo-SecureString $plainPassword -AsPlainText -Force
try {
    Export-PfxCertificate -Cert $certificate -FilePath $pfxPath -Password $password | Out-Null
    Write-Host 'Exported temporary signing key'
    [System.IO.File]::WriteAllBytes(
        $cerPath,
        $certificate.Export([System.Security.Cryptography.X509Certificates.X509ContentType]::Cert)
    )
    Write-Host 'Exported public certificate'
    Import-Certificate -FilePath $cerPath -CertStoreLocation Cert:\CurrentUser\Root | Out-Null
    Import-Certificate -FilePath $cerPath -CertStoreLocation Cert:\CurrentUser\TrustedPeople | Out-Null
    & $signTool sign /fd SHA256 /f $pfxPath /p $plainPassword $msix
    if ($LASTEXITCODE) {
        throw 'SignTool failed to sign the MSIX'
    }
    & $signTool verify /pa $msix
    if ($LASTEXITCODE) {
        throw 'SignTool failed to verify the MSIX signature'
    }
}
finally {
    foreach ($store in @('Cert:\CurrentUser\Root', 'Cert:\CurrentUser\TrustedPeople')) {
        $trustedCert = Join-Path $store $certificate.Thumbprint
        if (Test-Path $trustedCert) {
            Remove-Item $trustedCert -Force
        }
    }
    if (Test-Path $pfxPath) {
        Remove-Item $pfxPath -Force
    }
}
