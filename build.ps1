$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
$dll=(Get-ChildItem "$env:windir\Microsoft.NET\assembly\GAC_MSIL\System.Speech\*\System.Speech.dll" | Select-Object -First 1).FullName
if(!$dll){throw 'Windows .NET Framework System.Speech required'}
New-Item -ItemType Directory -Force bin | Out-Null
Copy-Item commands.txt bin -Force
$compiler="$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
foreach($type in 'exe','winexe'){
 $file=if($type -eq 'exe'){'bin\Tests.exe'}else{'bin\HelloPC.exe'}
 & $compiler /nologo /optimize+ /target:$type /out:$file /reference:$dll /reference:System.Net.Http.dll /reference:System.Web.Extensions.dll src\VoiceOrb.cs src\Assistant.cs src\Profile.cs src\Voice.cs
 if($LASTEXITCODE){throw 'Compilation failed'}
}
& .\bin\Tests.exe --test
if($LASTEXITCODE){throw 'Tests failed'}
Compress-Archive -Path bin\HelloPC.exe,bin\commands.txt,README.md,assets -DestinationPath bin\HelloPC-Windows.zip -Force
