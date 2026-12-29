$ErrorActionPreference = 'Stop'

$projectRoot = Split-Path -Parent $MyInvocation.MyCommand.Path
$rhpMain = Join-Path $projectRoot 'dist\RhinoQuickCmd.rhp'
$rhpNew = Join-Path $projectRoot 'dist\RhinoQuickCmd.new.rhp'
$rhpPath = $rhpMain
if ((Test-Path $rhpNew) -and (( -not (Test-Path $rhpMain) ) -or ((Get-Item $rhpNew).LastWriteTime -ge (Get-Item $rhpMain).LastWriteTime))) {
    $rhpPath = $rhpNew
}
Write-Host "Testing assembly: $rhpPath"

if (-not (Test-Path $rhpPath)) {
    throw "RHP file not found: $rhpPath"
}

$installKey = Get-ItemProperty 'HKLM:\SOFTWARE\McNeel\Rhinoceros\8.0\Install' -ErrorAction Stop
$rhinoSys = $installKey.Path

# Register assembly resolver for Rhino 8 DLLs
$script:rhinoSysForResolve = $rhinoSys
$resolver = [System.ResolveEventHandler]{
    param($sender, $args)
    $name = (New-Object System.Reflection.AssemblyName($args.Name)).Name
    $candidate = Join-Path $script:rhinoSysForResolve ($name + '.dll')
    if (Test-Path $candidate) {
        return [System.Reflection.Assembly]::LoadFrom($candidate)
    }
    return $null
}
[System.AppDomain]::CurrentDomain.add_AssemblyResolve($resolver)

[void][System.Reflection.Assembly]::LoadFrom((Join-Path $rhinoSys 'RhinoCommon.dll'))
[void][System.Reflection.Assembly]::LoadFrom((Join-Path $rhinoSys 'Eto.dll'))
[void][System.Reflection.Assembly]::LoadFrom((Join-Path $rhinoSys 'Rhino.UI.dll'))
$asm = [System.Reflection.Assembly]::LoadFrom($rhpPath)

$script:passed = 0
$script:failed = 0

function Assert-True($condition, $label) {
    if ($condition) {
        Write-Host "[PASS] $label" -ForegroundColor Green
        $script:passed++
    } else {
        Write-Host "[FAIL] $label" -ForegroundColor Red
        $script:failed++
    }
}

# 1. Assembly metadata & core plugin types
$guidAttr = $asm.GetCustomAttributes([System.Runtime.InteropServices.GuidAttribute], $false)
Assert-True ($guidAttr.Count -eq 1 -and $guidAttr[0].Value -eq '7E4F3A91-6B2C-4D8E-9A51-2C8F0E3B4D10') 'Assembly Guid attribute matches'

$types = $asm.GetTypes()
$pluginType = $types | Where-Object { $_.BaseType -ne $null -and $_.BaseType.FullName -eq 'Rhino.PlugIns.PlugIn' }
$cmdType = $types | Where-Object { $_.BaseType -ne $null -and $_.BaseType.FullName -eq 'Rhino.Commands.Command' }
$panelType = $types | Where-Object { $_.GetInterface('Rhino.UI.IPanel') -ne $null }

Assert-True ($pluginType -ne $null) 'Contains Rhino.PlugIns.PlugIn subclass'
Assert-True ($cmdType -ne $null) 'Contains Rhino.Commands.Command subclass'
Assert-True ($panelType -ne $null) 'Contains Rhino.UI.IPanel implementation'
if ($panelType -ne $null) {
    $panelGuid = $panelType.GetCustomAttributes([System.Runtime.InteropServices.GuidAttribute], $false)
    Assert-True ($panelGuid.Count -eq 1 -and -not [string]::IsNullOrEmpty($panelGuid[0].Value)) 'Panel class has GuidAttribute'
}

# 2. Default config counts & zero exact duplicates
$cfg = [RhinoQuickCmd.Services.ConfigStorage]::CreateDefaultConfig()
$cmdCount = ($cfg.Items | Where-Object { -not $_.IsSeparator }).Count
$sepCount = ($cfg.Items | Where-Object { $_.IsSeparator }).Count
Assert-True ($cmdCount -eq 81) "Default config has 81 commands (actual: $cmdCount)"
Assert-True ($sepCount -eq 5) "Default config has 5 separators (actual: $sepCount)"

$aliasMap = New-Object 'System.Collections.Generic.Dictionary[string,string]' ([System.StringComparer]::OrdinalIgnoreCase)
$aliasMap['A'] = '! _PlanarSrf'
$aliasMap['HH'] = '! _Sweep2'
$aliasMap['ZX'] = '! _Polyline'
$aliasResolver = [System.Func[string,string]]{
    param($key)
    $val = $null
    if ($aliasMap.TryGetValue($key, [ref]$val)) {
        return $val
    }
    return $null
}

$dupGroups = [RhinoQuickCmd.Services.CommandNormalizer]::FindDuplicateGroups($cfg.Items, $aliasResolver)
Assert-True ($dupGroups.Count -eq 0) "Default config has 0 exact duplicate groups (actual: $($dupGroups.Count))"
if ($dupGroups.Count -gt 0) {
    foreach ($g in $dupGroups) {
        Write-Host "  Duplicate group: $($g.NormalizedKey) -> $(($g.Items | ForEach-Object { $_.Name }) -join ', ')" -ForegroundColor Yellow
    }
}

# 3. SimpleJson round-trip (Chinese + quotes + Windows backslashes)
$json = [RhinoQuickCmd.Utils.SimpleJson]::SerializeConfig($cfg)
$cfg2 = [RhinoQuickCmd.Utils.SimpleJson]::DeserializeConfig($json)
Assert-True ($cfg2.Items.Count -eq $cfg.Items.Count) "SimpleJson round-trip item count matches ($($cfg2.Items.Count))"
Assert-True ($cfg2.Density -eq $cfg.Density) 'SimpleJson round-trip Density matches'

$scriptIdx = -1
for ($i = 0; $i -lt $cfg.Items.Count; $i++) {
    if ($cfg.Items[$i].Alias -eq 'FP') {
        $scriptIdx = $i
        break
    }
}
Assert-True ($scriptIdx -ge 0) 'Found FP script item in default config'
if ($scriptIdx -ge 0) {
    Assert-True ($cfg2.Items[$scriptIdx].Name -eq $cfg.Items[$scriptIdx].Name) 'Round-trip preserves Chinese item Name'
    Assert-True ($cfg2.Items[$scriptIdx].Macro -eq $cfg.Items[$scriptIdx].Macro) 'Round-trip preserves FP item Macro'
}

# Dedicated round-trip test for quotes and Windows backslashes
$quotedCfg = New-Object RhinoQuickCmd.Models.QuickCmdConfig
$quotedMacro = '!_-ScriptEditor _Run "C:\Scripts\demo.py"'
$quotedCfg.Items.Add([RhinoQuickCmd.Models.CommandItem]::CreateCommand('Demo', $quotedMacro, 'DM', 'Purple', $true))
$quotedJson = [RhinoQuickCmd.Utils.SimpleJson]::SerializeConfig($quotedCfg)
$quotedCfg2 = [RhinoQuickCmd.Utils.SimpleJson]::DeserializeConfig($quotedJson)
Assert-True ($quotedCfg2.Items.Count -eq 1 -and $quotedCfg2.Items[0].Macro -eq $quotedMacro) 'Round-trip preserves quoted Windows backslash script Macro'

# 4. Duplicate detection & alias expansion
$r1 = [RhinoQuickCmd.Services.CommandNormalizer]::CheckDuplicate($cfg.Items, 'PlanarSrf', '', $aliasResolver)
Assert-True ($r1.Kind -eq [RhinoQuickCmd.Services.DuplicateMatchKind]::ExactMatch) 'Detects PlanarSrf as ExactMatch'

$r2 = [RhinoQuickCmd.Services.CommandNormalizer]::CheckDuplicate($cfg.Items, '! _PlanarSrf', '', $aliasResolver)
Assert-True ($r2.Kind -eq [RhinoQuickCmd.Services.DuplicateMatchKind]::ExactMatch) 'Detects ! _PlanarSrf as ExactMatch'

$r3 = [RhinoQuickCmd.Services.CommandNormalizer]::CheckDuplicate($cfg.Items, 'A', '', $aliasResolver)
Assert-True ($r3.Kind -eq [RhinoQuickCmd.Services.DuplicateMatchKind]::ExactMatch -and $r3.Normalized.ExpandedFromAlias -eq 'A') 'Detects alias A as ExactMatch for PlanarSrf'

$r4 = [RhinoQuickCmd.Services.CommandNormalizer]::CheckDuplicate($cfg.Items, '! _ExtrudeCrv _Pause _Solid=_No', '', $aliasResolver)
Assert-True ($r4.Kind -eq [RhinoQuickCmd.Services.DuplicateMatchKind]::SamePrimaryDifferentArgs) 'Detects ExtrudeCrv different args as SamePrimaryDifferentArgs'

$r5 = [RhinoQuickCmd.Services.CommandNormalizer]::CheckDuplicate($cfg.Items, 'SomeBrandNewCommandXYZ', '', $aliasResolver)
Assert-True ($r5.Kind -eq [RhinoQuickCmd.Services.DuplicateMatchKind]::None) 'No false positive on unique command'

# 5. BuildExecutableScript tests
$i1 = [RhinoQuickCmd.Models.CommandItem]::CreateCommand('Test1', 'Sweep2', '', 'None', $true)
Assert-True ([RhinoQuickCmd.Services.CommandNormalizer]::BuildExecutableScript($i1) -eq '! _Sweep2') 'Plain ASCII command becomes ! _Sweep2'

$i2 = [RhinoQuickCmd.Models.CommandItem]::CreateCommand('Test2', "'_SelCrv", 'SW', 'None', $false)
Assert-True ([RhinoQuickCmd.Services.CommandNormalizer]::BuildExecutableScript($i2) -eq "'_SelCrv") 'Transparent command stays untouched'

$i3 = [RhinoQuickCmd.Models.CommandItem]::CreateCommand('Test3', '! _Move', 'ZZ', 'None', $true)
Assert-True ([RhinoQuickCmd.Services.CommandNormalizer]::BuildExecutableScript($i3) -eq '! _Move') 'Macro starting with ! is not double-prefixed'

$cnName = [string]([char]0x753B) + [string]([char]0x76F4) + [string]([char]0x7EBF)
$i4 = [RhinoQuickCmd.Models.CommandItem]::CreateCommand('Test4', $cnName, '', 'None', $true)
Assert-True ([RhinoQuickCmd.Services.CommandNormalizer]::BuildExecutableScript($i4) -eq ('! ' + $cnName)) 'Chinese command gets ! prefix without underscore'

$pyMacro = '!_-ScriptEditor _Run "C:\test\script.py"'
$i5 = [RhinoQuickCmd.Models.CommandItem]::CreateCommand('Test5', $pyMacro, 'FP', 'Purple', $true)
Assert-True ([RhinoQuickCmd.Services.CommandNormalizer]::BuildExecutableScript($i5) -eq $pyMacro) 'Python script macro stays untouched'

# 6. AutoSwitchIme config round-trip & backward compatibility
$cfg.AutoSwitchIme = $false
$cfg.SwitchChineseOnLeaveRhino = $true
$jsonIme = [RhinoQuickCmd.Utils.SimpleJson]::SerializeConfig($cfg)
$cfgIme = [RhinoQuickCmd.Utils.SimpleJson]::DeserializeConfig($jsonIme)
Assert-True ($cfgIme.AutoSwitchIme -eq $false -and $cfgIme.SwitchChineseOnLeaveRhino -eq $true) 'SimpleJson round-trip preserves IME flags'

$legacyJson = '{"version":1,"density":"Normal","showSearchBox":true,"showAliasBadge":true,"items":[]}'
$cfgLegacy = [RhinoQuickCmd.Utils.SimpleJson]::DeserializeConfig($legacyJson)
Assert-True ($cfgLegacy.AutoSwitchIme -eq $true -and $cfgLegacy.SwitchChineseOnLeaveRhino -eq $true) 'Legacy JSON defaults IME flags to true'

# 7. ImeAutoSwitchService.ClassifyWindow tests
$aMain = [RhinoQuickCmd.Services.ImeAutoSwitchService]::ClassifyWindow($true, $true, 'RhinoMain', 'Rhinoceros 8', $true, $true)
Assert-True ($aMain -eq [RhinoQuickCmd.Services.ImeTargetAction]::English) 'Main Rhino window -> English'

$aSave = [RhinoQuickCmd.Services.ImeAutoSwitchService]::ClassifyWindow($true, $false, '#32770', 'Save', $true, $true)
Assert-True ($aSave -eq [RhinoQuickCmd.Services.ImeTargetAction]::Chinese) 'Standard #32770 save dialog -> Chinese'

$aEdit = [RhinoQuickCmd.Services.ImeAutoSwitchService]::ClassifyWindow($true, $false, 'HwndWrapper', 'Edit', $true, $true)
$aEditCn = [RhinoQuickCmd.Services.ImeAutoSwitchService]::ClassifyWindow($true, $false, 'HwndWrapper', 'Text', $true, $true)
Assert-True ($aEdit -eq [RhinoQuickCmd.Services.ImeTargetAction]::None -and $aEditCn -eq [RhinoQuickCmd.Services.ImeTargetAction]::Chinese) 'Text window -> Chinese, unrelated panel -> None'

$aLeaveOn = [RhinoQuickCmd.Services.ImeAutoSwitchService]::ClassifyWindow($false, $false, 'WeChat', 'WeChat', $true, $true)
$aLeaveOff = [RhinoQuickCmd.Services.ImeAutoSwitchService]::ClassifyWindow($false, $false, 'WeChat', 'WeChat', $false, $true)
$aExtToExt = [RhinoQuickCmd.Services.ImeAutoSwitchService]::ClassifyWindow($false, $false, 'Chrome', 'Browser', $true, $false)
Assert-True ($aLeaveOn -eq [RhinoQuickCmd.Services.ImeTargetAction]::Chinese) 'Leaving Rhino (option ON) -> Chinese'
Assert-True ($aLeaveOff -eq [RhinoQuickCmd.Services.ImeTargetAction]::None) 'Leaving Rhino (option OFF) -> None'
Assert-True ($aExtToExt -eq [RhinoQuickCmd.Services.ImeTargetAction]::None) 'Switching between external apps -> None'

$btTitle = [string]([char]0x8BBE) + [string]([char]0x7F6E) + [string]([char]0x5FEB) + [string]([char]0x6377) + [string]([char]0x952E) + [string]([char]0x4E0E) + [string]([char]0x540D) + [string]([char]0x79F0)
$aBtEdit = [RhinoQuickCmd.Services.ImeAutoSwitchService]::ClassifyWindow($true, $false, 'HwndWrapper', $btTitle, $true, $true)
Assert-True ($aBtEdit -eq [RhinoQuickCmd.Services.ImeTargetAction]::Chinese) 'BoardTools EditToolButton dialog -> Chinese'

Write-Host ''
Write-Host "Summary: $script:passed passed, $script:failed failed"
if ($script:failed -gt 0) {
    exit 1
}
exit 0
