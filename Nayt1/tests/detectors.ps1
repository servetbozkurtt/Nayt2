# Detector'ları videodan alınmış karelerle sınar. Önce projeyi Debug derleyin.
$root = Split-Path $PSScriptRoot
Add-Type -AssemblyName System.Drawing, System.Windows.Forms
[void][Reflection.Assembly]::LoadFile("$root\bin\Debug\Nayt1.exe")
$inv = [System.Drawing.Bitmap]::new("$PSScriptRoot\fixtures\inventory.png")
$ware = [System.Drawing.Bitmap]::new("$PSScriptRoot\fixtures\warehouse.png")
$script:failed = 0
function Check($name, $ok) { if ($ok) { "ok    $name" } else { "HATA  $name"; $script:failed++ } }
function Pattern($frame, $slots) { -join ($slots | ForEach-Object { if ([Nayt1.Vision]::IsEmpty([Nayt1.Vision]::Icon($frame, $_))) { '.' } else { 'X' } }) }

function Load($path) { $b = [System.Drawing.Bitmap]::new($path); $r = $b.Clone([System.Drawing.Rectangle]::new(0, 0, $b.Width, $b.Height), 'Format24bppRgb'); $b.Dispose(); $r }
function Resize($b, $w, $h) { $r = [System.Drawing.Bitmap]::new($w, $h, 'Format24bppRgb'); $g = [System.Drawing.Graphics]::FromImage($r); $g.InterpolationMode = 'HighQualityBilinear'; $g.PixelOffsetMode = 'HighQuality'; $g.DrawImage($b, 0, 0, $w, $h); $g.Dispose(); $r }
function Find($frame, $name) { [Nayt1.Finder]::Window($frame, $name, [Nayt1.Finder]::Scales($frame.Size)) }

$i = Find $inv 'inventory'; $w = Find $ware 'warehouse'
Check 'inventory penceresi kayıttaki yerinde bulunur' ($i.At -eq [Nayt1.Layout]::InventoryTitle -and $i.Scale -eq 1)
Check 'warehouse penceresi kayıttaki yerinde bulunur' ($w.At -eq [Nayt1.Layout]::WarehouseTitle -and $w.Scale -eq 1)
Check 'warehouse ekranında inventory yok' (-not (Find $ware 'inventory'))
Check 'inventory ekranında warehouse yok' (-not (Find $inv 'warehouse'))

# Başka çözünürlük: arayüz aynı boyutta kalırsa (kırpma) ya da ekranla ölçeklenirse (küçültme).
$cropped = $inv.Clone([System.Drawing.Rectangle]::new(554, 0, 1366, 768), 'Format24bppRgb')
$c = Find $cropped 'inventory'
Check '1366x768, aynı boyutta arayüz bulunur' ($c.At.X -eq 1111 -and $c.Scale -eq 1)
$small = Resize $inv 1366 768
$s = Find $small 'inventory'
$slots = -join ([Nayt1.Layout]::InventorySlots | ForEach-Object { $p = [Nayt1.Layout]::Map($_, [Nayt1.Layout]::InventoryTitle, $s); if ([Nayt1.Vision]::IsEmpty([Nayt1.Vision]::Icon($small, $p, $s.Scale))) { '.' } else { 'X' } })
Check "1366x768, küçülen arayüzde yuvalar okunur ($slots)" ($slots -eq 'XXXXXXX....XXX.XXXXXXXXXXXXX')

# Kırık silah: broken-sword.png oyundan alınmış gerçek gösterge; tam kareye oyundaki yerine (sağ kenar) konur.
$gear = Load "$PSScriptRoot\fixtures\broken-sword.png"
function OnScreen($figure, $w, $h) {
    $f = Resize $inv 1920 1080
    $g = [System.Drawing.Graphics]::FromImage($f); $g.DrawImage($figure, [System.Drawing.Rectangle]::new(1920 - $figure.Width, 520, $figure.Width, $figure.Height)); $g.Dispose()
    if ($w -eq 1920) { $f } else { Resize $f $w $h }
}
foreach ($size in @(1920, 1080), @(1600, 900)) {
    $crop = [Nayt1.Indicator]::Durability().Read((OnScreen $gear $size[0] $size[1]))
    $red = if ($crop) { [Nayt1.Vision]::SwordRedness($crop) } else { -999 }
    Check ("kırık silah tanınır, {0} genişlik (kırmızılık {1:0})" -f $size[0], $red) ($red -ge [Nayt1.Vision]::BrokenRedness)
    $l = if ($crop) { [Nayt1.Vision]::LeftWeaponRedness($crop) } else { 999 }
    Check ("yalnız sağ el kırıkken sol el sağlam okunur, {0} genişlik ({1:0})" -f $size[0], $l) ($l -lt 25)
}

# Kırık sol el: gerçek örnek yok. Kırık kılıcın pikselleri figürün sağ yanına aynalanıp konur, sağdaki kılıç sağlam zemine silinir.
$left = $gear.Clone([System.Drawing.Rectangle]::new(0, 0, 105, 90), 'Format24bppRgb')
foreach ($y in 0..89) { foreach ($x in 0..45) {
    $c = $gear.GetPixel($x, $y); if ($c.R - ($c.G + $c.B) / 2 -lt 15) { continue }
    $left.SetPixel($x, $y, $gear.GetPixel(20, 10)); if (114 - $x -lt 105) { $left.SetPixel(114 - $x, $y, $c) }
} }
$crop = [Nayt1.Indicator]::Durability().Read((OnScreen $left 1920 1080))
$r = if ($crop) { [Nayt1.Vision]::SwordRedness($crop) } else { 999 }; $l = if ($crop) { [Nayt1.Vision]::LeftWeaponRedness($crop) } else { -999 }
Check ("yalnız sol el kırılınca sol tanınır, sağ sağlam (sağ {0:0}, sol {1:0})" -f $r, $l) ($l -ge [Nayt1.Vision]::BrokenRedness -and $r -lt 25)
$worst = -999
Get-ChildItem "$PSScriptRoot\fixtures\sword\*.png" | ForEach-Object { $c = Load $_.FullName; $m = [Nayt1.Vision]::LeftWeaponRedness($c); if ($m -gt $worst) { $worst = $m }; $c.Dispose() }
Check ("sağlam sol el hiçbir karede kırık sayılmaz (en yüksek {0:0})" -f $worst) ($worst -lt [Nayt1.Vision]::BrokenRedness)

# Takılma: konum ve EXP birlikte değişmezse.
function Stuck($step) { $d = [Nayt1.StuckDetector]::new(); $r = $false; foreach ($t in 0..40) { $v = & $step $t; if ($d.Update($v[0], $v[1], ([datetime]'2026-01-01').AddSeconds($t), 30)) { $r = $true } }; $r }
Check 'yerinde titreyen karakter takılmış sayılır' (Stuck { param($t) [System.Drawing.Point]::new(100 + $t % 2, 200), 19.75 })
Check 'yerinde canavar kesen karakter takılmış sayılmaz' (-not (Stuck { param($t) [System.Drawing.Point]::new(100, 200), (19 + [Math]::Floor($t / 15) / 100) }))
Check 'yürüyen karakter takılmış sayılmaz' (-not (Stuck { param($t) [System.Drawing.Point]::new(100 + $t, 200), 19.75 }))
Check 'konumu okunamayan karakter takılmış sayılmaz' (-not (Stuck { param($t) $null, 19.75 }))
Check 'hasarsız ekranda silah göstergesi yok' (-not [Nayt1.Indicator]::Durability().Read($inv))
Check 'çanta göstergesi tam karede bulunur' ($null -ne [Nayt1.Indicator]::Bag().Read($ware))

$weapon = [Nayt1.FullBagDetector]::new(); $everBroken = $false
Get-ChildItem "$PSScriptRoot\fixtures\sword\*.png" | Sort-Object Name | ForEach-Object {
    $crop = Load $_.FullName
    $time = ([datetime]'2026-01-01').AddSeconds([int]$_.BaseName / 1000)
    if ($weapon.Update([Nayt1.Vision]::SwordRedness($crop), $time, [Nayt1.Vision]::BrokenRedness, 4)) { $everBroken = $true }
}
Check 'yanıp sönen silah kırık sayılmaz (2.mp4, 37 sn)' (-not $everBroken)
$expected = 'XXXXXXX....XXX.XXXXXXXXXXXXX'
$a = Pattern $inv ([Nayt1.Layout]::InventorySlots)
Check "inventory dolu/boş yuvalar ($a)" ($a -eq $expected)
$b = Pattern $ware ([Nayt1.Layout]::WarehouseInventorySlots)
Check "warehouse dolu/boş yuvalar ($b)" ($b -eq $expected)

$bags = -join ([Nayt1.Layout]::MagicBags | ForEach-Object { if ([Nayt1.Vision]::IsColorful([Nayt1.Vision]::Icon($inv, $_))) { 'X' } else { '.' } })
Check "takılı Magic Bag sayısı ($bags)" ($bags -eq 'XX.')
$inBag = Pattern $inv ([Nayt1.Layout]::MagicBagSlots)
Check "Bag1 boş ($inBag)" ($inBag -eq ('.' * 12))

# Aynı eşya iki pencerede de eşleşmeli, farklı eşyalar eşleşmemeli.
$left = [Nayt1.Layout]::InventorySlots | ForEach-Object { [Nayt1.Vision]::Icon($inv, $_) }
$right = [Nayt1.Layout]::WarehouseInventorySlots | ForEach-Object { [Nayt1.Vision]::Icon($ware, $_) }
$worstSame = 0; $bestDifferent = 999
foreach ($i in 0..27) {
    if ($expected[$i] -eq '.') { continue }
    $d = [Nayt1.Vision]::Difference($left[$i], $right[$i]); if ($d -gt $worstSame) { $worstSame = $d }
    foreach ($j in 0..27) {
        if ($expected[$j] -eq '.' -or $i -eq $j) { continue }
        # aynı simgeyi kullanan yuvalar
        $twins = @(@(4, 5), @(11, 24), @(12, 23), @(13, 25), @(15..21) | Where-Object { $i -in $_ -and $j -in $_ }).Count -gt 0
        if ($twins) { continue }
        $d = [Nayt1.Vision]::Difference($left[$i], $right[$j]); if ($d -lt $bestDifferent) { $bestDifferent = $d }
    }
}
Check ("aynı eşyanın en büyük farkı {0:0.0} < 16" -f $worstSame) ($worstSame -lt 16)
Check ("farklı eşyaların en küçük farkı {0:0.0} >= 16" -f $bestDifferent) ($bestDifferent -ge 16)

$detector = [Nayt1.FullBagDetector]::new(); $t = [datetime]::UtcNow
Check 'kısa parlama dolu sayılmaz' (-not $detector.Update(1, $t, 0.7, 5) -and -not $detector.Update(1, $t.AddSeconds(3), 0.7, 5) -and -not $detector.Update(0.2, $t.AddSeconds(4), 0.7, 5) -and -not $detector.Update(1, $t.AddSeconds(6), 0.7, 5))
Check '5 sn kesintisiz parlak dolu sayılır' ($detector.Update(1, $t.AddSeconds(11), 0.7, 5))

# Videodan yarım saniyelik çanta simgesi kareleri (dosya adı = milisaniye).
$settings = [Nayt1.Profile]::new()
function FullTimes($from, $to) {
    $detector = [Nayt1.FullBagDetector]::new()
    Get-ChildItem "$PSScriptRoot\fixtures\bag\*.png" | Sort-Object Name | ForEach-Object {
        $s = [int]$_.BaseName / 1000
        if ($s -lt $from -or $s -gt $to) { return }
        $crop = [System.Drawing.Bitmap]::new($_.FullName)
        $time = ([datetime]'2026-01-01').AddSeconds($s)
        if ($detector.Update([Nayt1.Vision]::BagOpacity($crop), $time, $settings.BagOpacity, $settings.BagSeconds)) { $s }
        $crop.Dispose()
    }
}
Check 'yanıp sönerken dolu denmez (8-19 sn)' (@(FullTimes 8 19).Count -eq 0)
Check 'sürekli yanarken dolu denir (43-50 sn)' (@(FullTimes 43 50).Count -gt 0)

# Ölüm döngüsü (4.mp4 kareleri)
$dead = Load "$PSScriptRoot\fixtures\death\dead.png"
$middle = [System.Drawing.Rectangle]::new(480, 216, 960, 648)
function Dialog($frame) { [Nayt1.Finder]::Window($frame, 'death', [double[]]@(1), $null, $middle) }
Check 'ölüm penceresi tanınır' ((Dialog $dead).At -eq [System.Drawing.Point]::new(812, 476))
Check 'doğma noktası sorusu ölüm sayılmaz' (-not (Dialog (Load "$PSScriptRoot\fixtures\death\respawn-point.png")))
Check 'yürürken ölüm penceresi yok' (-not (Dialog (Load "$PSScriptRoot\fixtures\death\walking.png")))
foreach ($case in @(@('death\dead.png', 50.74), @('death\respawn-point.png', 55.74), @('death\walking.png', 53.24), @('death\exp3106.png', 31.06), @('inventory.png', 31.23), @('warehouse.png', 31.10))) {
    $exp = [Nayt1.Hud]::Exp((Load "$PSScriptRoot\fixtures\$($case[0])"))
    Check "EXP okunur: $($case[1]) -> $exp" ($null -ne $exp -and [math]::Abs($exp - $case[1]) -lt 0.001)
}
function P($level, $exp) { $p = [Nayt1.Progress]::new(); $p.Level = $level; $p.Exp = $exp; $p }
Check 'DC premium ölüm sayısı (54 %50.74 -> 54 %40 = 4, hedefin altına inmez)' ([Nayt1.Progress]::Deaths((P 54 50.74), (P 54 40), 2.5) -eq 4)
Check 'seviye geçişli hesap (54 %3 -> 53 %90, %5 = 2)' ([Nayt1.Progress]::Deaths((P 54 3), (P 53 90), 5) -eq 2)
$down = (P 54 1).After(98.5)
Check 'yüzde yükselince seviye düşer' ($down.Level -eq 53 -and $down.Exp -eq 98.5)
$threw = $false; try { [void](P 54 50).After(51) } catch { $threw = $true }
Check 'küçük EXP artışı döngüyü durdurur' $threw

foreach ($name in 'death\dead.png', 'death\respawn-point.png', 'death\walking.png', 'death\exp3106.png', 'inventory.png', 'warehouse.png') {
    $level = [Nayt1.Hud]::Level((Load "$PSScriptRoot\fixtures\$name"))
    Check "seviye okunur: $name -> $level" ($level -eq 54)
}

# Hedef doğrulama
$burning = Load "$PSScriptRoot\fixtures\death\target-burning.png"
$champion = Load "$PSScriptRoot\fixtures\death\target-champion.png"
Check 'seçili Burning Skeleton tanınır' ([Nayt1.Hud]::IsTargeted($burning, 'Burning Skeleton'))
Check 'Burning Skeleton, Champion sanılmaz' (-not [Nayt1.Hud]::IsTargeted($burning, 'Skeleton Champion'))
Check 'seçili Skeleton Champion tanınır (kenardaki canavar)' ([Nayt1.Hud]::IsTargeted($champion, 'Skeleton Champion'))
Check 'Champion, Burning sanılmaz' (-not [Nayt1.Hud]::IsTargeted($champion, 'Burning Skeleton'))
foreach ($case in @('burning', 'Burning Skeleton', 'Skeleton Champion'), @('champion', 'Skeleton Champion', 'Burning Skeleton')) {
    $dark = Load "$PSScriptRoot\fixtures\death\target-$($case[0])-dark.png"
    Check "koyu yapı önünde $($case[1]) tanınır, $($case[2]) sanılmaz" ([Nayt1.Hud]::IsTargeted($dark, $case[1]) -and -not [Nayt1.Hud]::IsTargeted($dark, $case[2]))
}
Check 'hedef yokken eşleşme yok' (-not [Nayt1.Hud]::IsTargeted((Load "$PSScriptRoot\fixtures\death\walking.png"), 'Burning Skeleton'))
Check 'başka canavar kabul edilmez' (-not [Nayt1.Hud]::IsTargeted($inv, 'Burning Skeleton'))

# Ağırlık okuma (envanter ekranı: 689.0/2435.0)
$wc = 0.0; $wk = 0.0
$wm = Find $inv 'inventory'
$wok = [Nayt1.Weight]::TryRead($inv, $wm, [ref]$wc, [ref]$wk)
Check ("ağırlık okunur: 689.0/2435.0 ($([Nayt1.Weight]::LastTrace))") ($wok -and $wc -eq 689.0 -and $wk -eq 2435.0)
Check 'envanter kapalı karede ağırlık okunmaz' (-not [Nayt1.Weight]::TryRead($burning, $wm, [ref]$wc, [ref]$wk))

# Konum: 1920x1200 PC'de rakamlar birbirine değiyor
Check 'konum okunur, bitişik rakamlar (946,457)' ([Nayt1.Hud]::Position((Load "$PSScriptRoot\fixtures\position-1200a.png")) -eq [System.Drawing.Point]::new(946, 457))
Check 'konum okunur, bitişik rakamlar (953,402)' ([Nayt1.Hud]::Position((Load "$PSScriptRoot\fixtures\position-1200b.png")) -eq [System.Drawing.Point]::new(953, 402))

# Genie paneli ve çöp onayı
Check 'Genie çalışıyor (kare simge)' ([Nayt1.GeniePanel]::new($null).Read($inv) -eq 'Running')
Check 'Genie durmuş (üçgen simge)' ([Nayt1.GeniePanel]::new($null).Read((Load "$PSScriptRoot\fixtures\death\walking.png")) -eq 'Stopped')
$dm = [Nayt1.Match]::new(); $dm.Scale = 1; $dm.At = [System.Drawing.Point]::new(112, 33)
Check 'çöp onay penceresi görülür' ($null -ne [Nayt1.TrashDisposer]::DestroyConfirm((Load "$PSScriptRoot\fixtures\destroy-dialog.png"), $dm))
Check 'pencere yokken Confirm görülmez' ($null -eq [Nayt1.TrashDisposer]::DestroyConfirm((Load "$PSScriptRoot\fixtures\destroy-none.png"), $dm))

# Town düğmesi ve VIP deposunun boş yuvaları
$tb = [Nayt1.Town]::Button($inv)
Check "Town düğmesi bulunur ($tb)" ($null -ne $tb -and [Math]::Abs($tb.X - 1662) -le 3 -and [Math]::Abs($tb.Y - 1058) -le 3)
$wh = Load "$PSScriptRoot\fixtures\warehouse.png"
$whm = Find $wh 'warehouse'
$slots = [System.Drawing.Point[]]([Nayt1.Layout]::WarehouseSlots | ForEach-Object { [Nayt1.Layout]::Map($_, [Nayt1.Layout]::WarehouseTitle, $whm) })
$emptyVip = [Nayt1.StorageScreen]::CountEmpty($wh, $slots, $whm.Scale)
Check "VIP deposunda 48 yuvanın 44ü boş ($emptyVip)" ($emptyVip -eq 44)

# Seviye: 56 bir ara 55 okunuyordu ('6' şablonu yanlıştı)
foreach ($level in 56, 61, 81) { $got = [Nayt1.Hud]::Level((Load "$PSScriptRoot\fixtures\level-$level.png")); Check "seviye $level okunur ($got; $([Nayt1.Hud]::LastLevelTrace))" ($got -eq $level) }

# Genie ayar penceresi: başlık kırpmada (175,25)
$gw = [Nayt1.Match]::new(); $gw.Scale = 1; $gw.At = [System.Drawing.Point]::new(175, 25)
Check 'Genie Attack On görülür' ([Nayt1.GenieAttack]::Mode((Load "$PSScriptRoot\fixtures\genie-attack-on.png"), $gw) -eq $true)
$offMode = [Nayt1.GenieAttack]::Mode((Load "$PSScriptRoot\fixtures\genie-attack-off.png"), $gw)
Check 'Genie Attack Off görülür' ($null -ne $offMode -and $offMode -eq $false)
Check 'başka sekmede Attack durumu okunmaz' ($null -eq [Nayt1.GenieAttack]::Mode((Load "$PSScriptRoot\fixtures\genie-explanation.png"), $gw))

# Magic Bag paneli: envanter başlığı kırpmada (145,14)
$bw = [Nayt1.Match]::new(); $bw.Scale = 1; $bw.At = [System.Drawing.Point]::new(145, 14)
Check 'Magic Bag paneli açık görülür' ([Nayt1.StorageScreen]::BagPanelOpen((Load "$PSScriptRoot\fixtures\bagpanel-open.png"), $bw) -eq $true)
$closed = [Nayt1.StorageScreen]::BagPanelOpen((Load "$PSScriptRoot\fixtures\bagpanel-closed.png"), $bw)
Check 'Magic Bag paneli kapalı görülür' ($null -ne $closed -and $closed -eq $false)

# Sohbet yazma satırı: açıkken tuşlar oyuna gitmez
foreach ($state in 'open', 'closed') {
    $screen = [System.Drawing.Bitmap]::new(1920, 1080); $g = [System.Drawing.Graphics]::FromImage($screen)
    $g.DrawImage((Load "$PSScriptRoot\fixtures\chat-$state.png"), 0, 975, 330, 30); $g.Dispose()
    Check "sohbet satırı: $state" ([Nayt1.Chat]::IsOpen($screen) -eq ($state -eq 'open'))
}

# Miktar kutusu: normal ve parlak düğmeyle; VIP başlığı kırpmada (280,-128) olurdu, kutu her yerde aranır
foreach ($pair in @(@('12345', 12345), @('67890', 67890), @('lit-209', 209))) {
    $screen = [System.Drawing.Bitmap]::new(800, 480); $g = [System.Drawing.Graphics]::FromImage($screen)
    $g.DrawImage((Load "$PSScriptRoot\fixtures\quantity-$($pair[0]).png"), 400, 60, 350, 160); $g.Dispose()
    $box = [Nayt1.QuantityBox]::FindAnywhere($screen)
    $read = if ($null -ne $box) { [Nayt1.QuantityBox]::Read($screen, $box) }
    Check "miktar kutusu $($pair[0]) okunur ($read)" ($read -eq $pair[1])
}

"başarısız: $script:failed"
exit $script:failed
