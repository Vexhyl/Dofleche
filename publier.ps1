# Compile, teste et publie la version indiquee dans Directory.Build.props.
# -SansEnvoi : prepare seulement dist\Dofleche.zip.
param([switch]$SansEnvoi)
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
function Invoke-Step($what) { if ($LASTEXITCODE) { throw "Echec : $what" } }

$version = ([xml](Get-Content Directory.Build.props -Raw)).Project.PropertyGroup.Version
dotnet run --project tests; Invoke-Step 'tests'
if (Test-Path dist) { Remove-Item dist -Recurse -Force }
foreach ($project in 'src', 'updater') {
    dotnet publish $project -c Release -o dist\app -v q -p:DebugType=none; Invoke-Step $project
}
Compress-Archive dist\app\* dist\Dofleche.zip
if ($SansEnvoi) { "Archive prete : dist\Dofleche.zip ($version)"; return }

if (git status --porcelain) { throw 'Des modifications ne sont pas commitees.' }
git fetch -q; Invoke-Step 'git fetch'
$commit = git rev-parse HEAD
if (-not (git branch -r --contains $commit)) { throw 'Envoie d''abord le commit sur GitHub (git push).' }
gh release create "v$version" dist\Dofleche.zip --target $commit --title "Dofleche $version" --generate-notes
Invoke-Step 'gh release create'
