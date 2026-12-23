# Draw the original Pull pixel fish and encode a multi-resolution Windows icon.
Add-Type -AssemblyName System.Drawing
$palette=@{n='050A14';b='101D33';c='4DE3FF';w='E8F1FF';r='FF5D8F';s='2089B0';g='FFD166'}
$rows=@(
'..nnnnnnnnnnnn..',
'.nbbbbbbbbbbbbn.',
'nbbbbbbbbbbbgbbn',
'nbbbccccccbbbbbn',
'nbbcccwwwwccbbbn',
'nbbcccnnncwccbbn',
'nbbcccnnncnccbbn',
'nbbcccnnnccccbbn',
'nbbccccccccsbbbn',
'nbbcccssssbbbbbn',
'nbbcccbbrbbbbbbn',
'nbbsccrrrbbbbgbn',
'nbrrsrrbbrbbbbbn',
'nbrrbbrrbbbbbbbn',
'.nbbbbbbbbbbbbn.',
'..nnnnnnnnnnnn..')
$assets=Join-Path $PSScriptRoot 'assets'
$sizes=16,20,24,32,40,48,64,128,256
$writer=[IO.BinaryWriter]::new([IO.File]::Create("$assets\Pull.ico"))
$writer.Write([uint16]0);$writer.Write([uint16]1);$writer.Write([uint16]$sizes.Count)
$offset=6+16*$sizes.Count
$chunks=@()
foreach($size in $sizes){
 $bmp=[Drawing.Bitmap]::new($size,$size)
 for($y=0;$y -lt $size;$y++){for($x=0;$x -lt $size;$x++){
  $v=$rows[[math]::Floor(($y+.5)*16/$size)][[math]::Floor(($x+.5)*16/$size)].ToString()
  if($v -ne '.'){$bmp.SetPixel($x,$y,[Drawing.ColorTranslator]::FromHtml('#'+$palette[$v]))}
 }}
 $ms=[IO.MemoryStream]::new()
 $bmp.Save($ms,[Drawing.Imaging.ImageFormat]::Png)
 $bytes=$ms.ToArray()
 if($size -eq 256){[IO.File]::WriteAllBytes("$assets\logo.png",$bytes)}
 $chunks+=,$bytes
 $writer.Write([byte]($size%256));$writer.Write([byte]($size%256));$writer.Write([uint16]0)
 $writer.Write([uint16]1);$writer.Write([uint16]32);$writer.Write([int]$bytes.Length);$writer.Write([int]$offset)
 $offset+=$bytes.Length
 $bmp.Dispose();$ms.Dispose()
}
foreach($block in $chunks){$writer.Write([byte[]]$block)}
$writer.Dispose()

