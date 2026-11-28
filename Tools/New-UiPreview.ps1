[CmdletBinding()]
param(
    [Parameter(Mandatory, Position = 0)]
    [string[]] $ImagePath,

    [ValidateRange(256, 1920)]
    [int] $MaxEdge = 960,

    [ValidateRange(32, 512)]
    [int] $MaxKiB = 56,

    # x, y, width, height in source pixels. Use one source image per crop.
    [ValidateCount(4, 4)]
    [int[]] $Crop
)

$ErrorActionPreference = 'Stop'
if ($Crop -and $ImagePath.Count -ne 1) {
    throw '-Crop requires exactly one source image.'
}

Add-Type -AssemblyName System.Drawing
$jpegCodec = [System.Drawing.Imaging.ImageCodecInfo]::GetImageEncoders() |
    Where-Object MimeType -eq 'image/jpeg' | Select-Object -First 1
$maxBytes = $MaxKiB * 1KB
# Shell and image tools can have different private temp directories on Windows.
$projectRoot = Split-Path -Parent $PSScriptRoot
$outputDirectory = Join-Path $projectRoot ('.godot/codex-ui-previews/' + [guid]::NewGuid().ToString('N'))
[void] [IO.Directory]::CreateDirectory($outputDirectory)

foreach ($path in $ImagePath) {
    $file = Get-Item -LiteralPath $path
    $source = [System.Drawing.Image]::FromFile($file.FullName)
    try {
        $bounds = [System.Drawing.Rectangle]::new(0, 0, $source.Width, $source.Height)
        if ($Crop) {
            $x, $y, $width, $height = $Crop
            if ($x -lt 0 -or $y -lt 0 -or $width -lt 1 -or $height -lt 1 -or
                $width -gt ($source.Width - $x) -or $height -gt ($source.Height - $y)) {
                throw "Crop exceeds the image bounds ($($source.Width) x $($source.Height))."
            }
            $bounds = [System.Drawing.Rectangle]::new($x, $y, $width, $height)
        }

        $scale = [Math]::Min(1.0, $MaxEdge / [double][Math]::Max($bounds.Width, $bounds.Height))
        $previewBytes = $null
        $format = 'jpg'
        do {
            $previewWidth = [Math]::Max(1, [int][Math]::Round($bounds.Width * $scale))
            $previewHeight = [Math]::Max(1, [int][Math]::Round($bounds.Height * $scale))
            $size = [System.Drawing.Rectangle]::new(0, 0, $previewWidth, $previewHeight)
            $preview = [System.Drawing.Bitmap]::new($previewWidth, $previewHeight)
            try {
                $graphics = [System.Drawing.Graphics]::FromImage($preview)
                try {
                    $graphics.Clear([System.Drawing.Color]::Black)
                    $graphics.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
                    $graphics.DrawImage($source, $size, $bounds, [System.Drawing.GraphicsUnit]::Pixel)
                } finally {
                    $graphics.Dispose()
                }

                $stream = [IO.MemoryStream]::new()
                try {
                    # Preserve pixel detail in small crops when lossless encoding fits.
                    if ($Crop -and $scale -eq 1.0) {
                        $preview.Save($stream, [System.Drawing.Imaging.ImageFormat]::Png)
                        if ($stream.Length -le $maxBytes) {
                            $format = 'png'
                            $previewBytes = $stream.ToArray()
                        }
                    }
                    if (-not $previewBytes) {
                        foreach ($quality in @(88, 76, 64, 52)) {
                            $stream.SetLength(0)
                            $stream.Position = 0
                            $parameters = [System.Drawing.Imaging.EncoderParameters]::new(1)
                            try {
                                $parameters.Param[0] = [System.Drawing.Imaging.EncoderParameter]::new(
                                    [System.Drawing.Imaging.Encoder]::Quality, [long]$quality)
                                $preview.Save($stream, $jpegCodec, $parameters)
                            } finally {
                                $parameters.Dispose()
                            }
                            if ($stream.Length -le $maxBytes) {
                                $previewBytes = $stream.ToArray()
                                break
                            }
                        }
                    }
                } finally {
                    $stream.Dispose()
                }
            } finally {
                $preview.Dispose()
            }
            $scale *= 0.8
        } until ($previewBytes)

        $previewPath = Join-Path $outputDirectory ($file.Name + '.preview.' + $format)
        # Different source folders can contain screenshots with the same name.
        if ([IO.File]::Exists($previewPath)) {
            $previewPath = Join-Path $outputDirectory ([guid]::NewGuid().ToString('N') + '.' + $format)
        }
        [IO.File]::WriteAllBytes($previewPath, $previewBytes)
        [pscustomobject]@{
            OriginalPath = $file.FullName
            OriginalWidth = $source.Width
            OriginalHeight = $source.Height
            OriginalBytes = $file.Length
            PreviewPath = $previewPath
            PreviewWidth = $previewWidth
            PreviewHeight = $previewHeight
            PreviewBytes = $previewBytes.Length
        }
    } finally {
        $source.Dispose()
    }
}
