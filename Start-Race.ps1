param([int]$Port=8080, [switch]$LocalOnly, [switch]$SelfTest)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
Add-Type -Path (Join-Path $root 'RaceServer.cs') -ReferencedAssemblies @('System.dll','System.Core.dll','System.Web.Extensions.dll')
if ($SelfTest) { [RaceServer]::SelfTest($root) } else { [RaceServer]::Run($root,$Port,[bool]$LocalOnly) }
