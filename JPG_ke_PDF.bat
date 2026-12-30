<# :
@echo off
set "SELF=%~f0"
powershell -NoProfile -ExecutionPolicy Bypass -STA -WindowStyle Hidden -Command "Invoke-Expression ([IO.File]::ReadAllText($env:SELF))"
exit /b
#>
Add-Type -AssemblyName System.Windows.Forms, System.Drawing
[Windows.Forms.Application]::EnableVisualStyles()
$inv = [Globalization.CultureInfo]::InvariantCulture
function Num($n) { ([double]$n).ToString('0.####', $inv) }

function Get-JpgInfo([byte[]]$b) {
    if ($b.Length -lt 4 -or $b[0] -ne 0xFF -or $b[1] -ne 0xD8) { throw 'Bukan file JPG.' }
    $r = @{ W=0; H=0; C=0; Dx=0.0; Dy=0.0; Rot=0; Adobe=$false }
    $p = 2
    while ($p + 4 -lt $b.Length) {
        if ($b[$p] -ne 0xFF) { $p++; continue }
        $m = $b[$p+1]
        if ($m -eq 0xFF) { $p++; continue }
        if ($m -eq 1 -or ($m -ge 0xD0 -and $m -le 0xD8)) { $p += 2; continue }
        if ($m -eq 0xDA -or $m -eq 0xD9) { break }
        $len = $b[$p+2]*256 + $b[$p+3]
        $d = $p + 4
        if ($m -ge 0xC0 -and $m -le 0xCF -and $m -ne 0xC4 -and $m -ne 0xC8 -and $m -ne 0xCC) {
            if ($m -gt 0xC2 -or $b[$d] -ne 8) { throw 'Jenis JPG ini tidak didukung.' }
            $r.H = $b[$d+1]*256 + $b[$d+2]
            $r.W = $b[$d+3]*256 + $b[$d+4]
            $r.C = $b[$d+5]
        }
        elseif ($m -eq 0xE0 -and $len -ge 14 -and $b[$d] -eq 0x4A -and $b[$d+1] -eq 0x46) {
            $k = 0; if ($b[$d+7] -eq 1) { $k = 1 } elseif ($b[$d+7] -eq 2) { $k = 2.54 }
            if ($k) { $r.Dx = ($b[$d+8]*256 + $b[$d+9])*$k; $r.Dy = ($b[$d+10]*256 + $b[$d+11])*$k }
        }
        elseif ($m -eq 0xE1 -and $len -ge 16 -and $b[$d] -eq 0x45 -and $b[$d+1] -eq 0x78) {
            try { Read-Exif $b ($d+6) $r } catch {}
        }
        elseif ($m -eq 0xEE -and $b[$d] -eq 0x41 -and $b[$d+1] -eq 0x64) { $r.Adobe = $true }
        $p += 2 + $len
    }
    if (-not $r.W -or -not $r.H) { throw 'Ukuran gambar tidak terbaca.' }
    $r
}

function Read-Exif([byte[]]$b, $t, $r) {
    $le = $b[$t] -eq 0x49
    function U($o, $n) {
        $v = 0
        for ($i=0; $i -lt $n; $i++) {
            $j = if ($le) { $n-1-$i } else { $i }
            $v = $v*256 + $b[$o+$j]
        }
        $v
    }
    $ifd = $t + (U ($t+4) 4)
    $count = U $ifd 2
    $x = 0; $y = 0; $unit = 2
    for ($e=0; $e -lt $count; $e++) {
        $o = $ifd + 2 + 12*$e
        $tag = U $o 2
        if ($tag -eq 0x112) { $r.Rot = @{3=180; 6=90; 8=270}[[int](U ($o+8) 2)] }
        if ($tag -eq 0x128) { $unit = U ($o+8) 2 }
        if ($tag -eq 0x11A -or $tag -eq 0x11B) {
            $q = $t + (U ($o+8) 4)
            $den = U ($q+4) 4
            if ($den) { if ($tag -eq 0x11A) { $x = (U $q 4)/$den } else { $y = (U $q 4)/$den } }
        }
    }
    if (-not $r.Dx -and $x -and $y) {
        $k = if ($unit -eq 3) { 2.54 } else { 1 }
        $r.Dx = $x*$k; $r.Dy = $y*$k
    }
}

function Out-Text($s, $text) {
    $a = [Text.Encoding]::ASCII.GetBytes($text)
    $s.Write($a, 0, $a.Length)
}

function Save-Pdf([string[]]$files, [string]$out) {
    $tmp = "$out.tmp"
    $s = [IO.File]::Create($tmp)
    try {
        $n = $files.Count
        $off = New-Object long[] (3 + 3*$n)
        Out-Text $s "%PDF-1.4`n"
        $off[1] = $s.Position
        Out-Text $s "1 0 obj`n<< /Type /Catalog /Pages 2 0 R >>`nendobj`n"
        $kids = (0..($n-1) | ForEach-Object { "$(3+3*$_) 0 R" }) -join ' '
        $off[2] = $s.Position
        Out-Text $s "2 0 obj`n<< /Type /Pages /Count $n /Kids [$kids] >>`nendobj`n"
        for ($i=0; $i -lt $n; $i++) {
            [byte[]]$jpg = [IO.File]::ReadAllBytes($files[$i])
            try { $f = Get-JpgInfo $jpg } catch { throw "$($files[$i]): $_" }
            $dx = if ($f.Dx -gt 1) { $f.Dx } else { 96 }
            $dy = if ($f.Dy -gt 1) { $f.Dy } else { 96 }
            $w = $f.W*72/$dx; $h = $f.H*72/$dy
            # batas halaman PDF 14400 pt; piksel gambar tidak berubah
            $fit = [Math]::Min([double]1, 14400/[Math]::Max($w,$h))
            $w *= $fit; $h *= $fit
            $pg = 3+3*$i; $ct = $pg+1; $im = $pg+2
            $rot = [int]$f.Rot
            $off[$pg] = $s.Position
            Out-Text $s "$pg 0 obj`n<< /Type /Page /Parent 2 0 R /MediaBox [0 0 $(Num $w) $(Num $h)] /Rotate $rot /Resources << /XObject << /I $im 0 R >> >> /Contents $ct 0 R >>`nendobj`n"
            $draw = "q $(Num $w) 0 0 $(Num $h) 0 0 cm /I Do Q"
            $off[$ct] = $s.Position
            Out-Text $s "$ct 0 obj`n<< /Length $($draw.Length) >>`nstream`n$draw`nendstream`nendobj`n"
            $cs = switch ($f.C) { 1 {'/DeviceGray'} 4 {'/DeviceCMYK'} default {'/DeviceRGB'} }
            $dec = if ($f.C -eq 4 -and $f.Adobe) { '/Decode [1 0 1 0 1 0 1 0]' } else { '' }
            $off[$im] = $s.Position
            Out-Text $s "$im 0 obj`n<< /Type /XObject /Subtype /Image /Width $($f.W) /Height $($f.H) /ColorSpace $cs $dec /BitsPerComponent 8 /Filter /DCTDecode /Length $($jpg.Length) >>`nstream`n"
            $s.Write($jpg, 0, $jpg.Length)
            Out-Text $s "`nendstream`nendobj`n"
        }
        $xref = $s.Position
        $size = $off.Length
        Out-Text $s "xref`n0 $size`n0000000000 65535 f `n"
        for ($i=1; $i -lt $size; $i++) { Out-Text $s ("{0:D10} 00000 n `n" -f $off[$i]) }
        Out-Text $s "trailer`n<< /Size $size /Root 1 0 R >>`nstartxref`n$xref`n%%EOF"
        $s.Close()
        Move-Item -LiteralPath $tmp -Destination $out -Force
    }
    finally {
        $s.Close()
        if (Test-Path -LiteralPath $tmp) { Remove-Item -LiteralPath $tmp }
    }
}

$form = New-Object Windows.Forms.Form -Property @{ Text='JPG ke PDF (tanpa kompres)'; ClientSize='620,420'; StartPosition='CenterScreen'; AllowDrop=$true; MinimumSize='520,350' }
$list = New-Object Windows.Forms.ListBox -Property @{ Location='10,10'; Size='480,330'; SelectionMode='MultiExtended'; HorizontalScrollbar=$true; Anchor='Top,Bottom,Left,Right' }
$merge = New-Object Windows.Forms.CheckBox -Property @{ Text='Gabung jadi 1 PDF'; Location='10,350'; AutoSize=$true; Checked=$true; Anchor='Bottom,Left' }
$status = New-Object Windows.Forms.Label -Property @{ Text='Seret file JPG ke sini, atau klik Tambah.'; Location='10,385'; Size='600,25'; Anchor='Bottom,Left,Right' }
$form.Controls.AddRange(@($list, $merge, $status))

function Add-Files($paths) {
    $sorted = $paths | Where-Object { $_ -match '\.jpe?g$' } |
        Sort-Object { [regex]::Replace($_, '\d+', { param($m) $m.Value.PadLeft(12,'0') }) }
    foreach ($p in $sorted) { [void]$list.Items.Add($p) }
    $total = 0
    foreach ($p in $list.Items) { $total += (Get-Item -LiteralPath $p).Length }
    $status.Text = "$($list.Items.Count) file, total $([Math]::Round($total/1MB,2)) MB"
}

function Move-Sel($step) {
    $i = $list.SelectedIndex; $j = $i + $step
    if ($i -lt 0 -or $j -lt 0 -or $j -ge $list.Items.Count) { return }
    $v = $list.Items[$i]
    $list.Items.RemoveAt($i); $list.Items.Insert($j, $v)
    $list.ClearSelected(); $list.SetSelected($j, $true)
}

function Add-Button($text, $y, $action) {
    $btn = New-Object Windows.Forms.Button -Property @{ Text=$text; Location="500,$y"; Size='110,32'; Anchor='Top,Right' }
    $btn.Add_Click($action)
    $form.Controls.Add($btn)
}

Add-Button 'Tambah...' 10 {
    $d = New-Object Windows.Forms.OpenFileDialog -Property @{ Filter='JPG|*.jpg;*.jpeg'; Multiselect=$true }
    if ($d.ShowDialog() -eq 'OK') { Add-Files $d.FileNames }
}
Add-Button 'Naik' 50 { Move-Sel -1 }
Add-Button 'Turun' 90 { Move-Sel 1 }
Add-Button 'Hapus' 130 { foreach ($v in @($list.SelectedItems)) { $list.Items.Remove($v) }; Add-Files @() }
Add-Button 'Kosongkan' 170 { $list.Items.Clear(); Add-Files @() }
Add-Button 'BUAT PDF' 240 {
    if (-not $list.Items.Count) { return }
    $files = [string[]]@($list.Items)
    try {
        if ($merge.Checked) {
            $d = New-Object Windows.Forms.SaveFileDialog -Property @{ Filter='PDF|*.pdf'; FileName=[IO.Path]::GetFileNameWithoutExtension($files[0]) + '.pdf' }
            if ($d.ShowDialog() -ne 'OK') { return }
            $status.Text = 'Memproses...'; $status.Refresh()
            Save-Pdf $files $d.FileName
            $msg = "Selesai: $([Math]::Round((Get-Item -LiteralPath $d.FileName).Length/1MB,2)) MB"
        } else {
            foreach ($f in $files) {
                $out = [IO.Path]::ChangeExtension($f, '.pdf')
                $k = 1
                while (Test-Path -LiteralPath $out) {
                    $out = [IO.Path]::ChangeExtension($f, $null).TrimEnd('.') + " ($k).pdf"; $k++
                }
                $status.Text = "Memproses $f"; $status.Refresh()
                Save-Pdf @($f) $out
            }
            $msg = "Selesai: $($files.Count) PDF disimpan di folder asal JPG."
        }
        $status.Text = $msg
        [void][Windows.Forms.MessageBox]::Show($msg)
    } catch {
        $status.Text = 'Gagal.'
        [void][Windows.Forms.MessageBox]::Show("Gagal: $_")
    }
}

$form.Add_DragEnter({ param($s,$e) if ($e.Data.GetDataPresent('FileDrop')) { $e.Effect = 'Copy' } })
$form.Add_DragDrop({ param($s,$e) Add-Files $e.Data.GetData('FileDrop') })
[void]$form.ShowDialog()
