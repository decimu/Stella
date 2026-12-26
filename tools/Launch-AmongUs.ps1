# 開発用の Among Us を Count 個起動し、DISPLAY1 → DISPLAY4 の順に 2×2 ずつ並べる（5個目からは DISPLAY4）。
# 続けて起動すると書き込みに失敗するので、IntervalSeconds 秒ずつあけて起動する。
param(
	[Parameter(Mandatory)][string]$GameDir,
	[int]$Count = 1,
	[int]$IntervalSeconds = 8,
	[string[]]$Displays = @('DISPLAY1', 'DISPLAY4')
)

if ($Count -le 0) { return }
$exe = Join-Path $GameDir "Among Us.exe"

Add-Type -AssemblyName System.Windows.Forms
Add-Type @"
using System;
using System.Runtime.InteropServices;
public static class StellaWindow {
	[DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int hh, uint flags);
}
"@

# 並べる先の画面。見つからない画面は飛ばし、1つもなければメイン画面を使う
$all = [System.Windows.Forms.Screen]::AllScreens
$screens = @(foreach ($d in $Displays) { $all | Where-Object { $_.DeviceName -eq "\\.\$d" } })
if ($screens.Count -eq 0) { $screens = @([System.Windows.Forms.Screen]::PrimaryScreen) }

# 各画面を 2×2 のマスに分ける（1個だけのときは1画面まるごと1マス）
$perRow = if ($Count -eq 1) { 1 } else { 2 }
$cells = foreach ($s in $screens) {
	$a = $s.WorkingArea
	$cw = [int]($a.Width / $perRow); $ch = [int]($a.Height / $perRow)
	for ($r = 0; $r -lt $perRow; $r++) { for ($c = 0; $c -lt $perRow; $c++) { ,@(($a.X + $c * $cw), ($a.Y + $r * $ch), $cw, $ch) } }
}
# 1個のときは画面の8割くらいの大きさで中央に置く
if ($Count -eq 1) {
	$c = $cells[0]; $w = [int]($c[2] * 0.8); $h = [int]($w * 9 / 16)
	$cells = @(,@(($c[0] + [int](($c[2] - $w) / 2)), ($c[1] + [int](($c[3] - $h) / 2)), $w, $h))
}

$procs = @()
for ($i = 0; $i -lt $Count; $i++) {
	if ($i -gt 0) { Start-Sleep -Seconds $IntervalSeconds }
	$c = $cells[[math]::Min($i, $cells.Count - 1)]
	$procs += Start-Process $exe -ArgumentList "-screen-fullscreen 0 -screen-width $($c[2]) -screen-height $($c[3])" -PassThru
}

# 窓ができたものから順にマスへ動かす（最大2分待つ）。マスが足りない分はそのまま
$placed = @{}
$deadline = (Get-Date).AddMinutes(2)
while ($placed.Count -lt $procs.Count -and (Get-Date) -lt $deadline) {
	for ($i = 0; $i -lt $procs.Count; $i++) {
		if ($placed.ContainsKey($i)) { continue }
		$p = $procs[$i]; $p.Refresh()
		if ($p.HasExited -or $i -ge $cells.Count) { $placed[$i] = $true; continue }
		if ($p.MainWindowHandle -ne [IntPtr]::Zero) {
			$c = $cells[$i]
			# 0x0004 = SWP_NOZORDER
			[StellaWindow]::SetWindowPos($p.MainWindowHandle, [IntPtr]::Zero, $c[0], $c[1], $c[2], $c[3], 0x0004) | Out-Null
			$placed[$i] = $true
		}
	}
	Start-Sleep -Milliseconds 500
}
