param([Parameter(Mandatory)][string]$SourceDirectory,
    [Parameter(Mandatory)][string]$OutputDirectory,
    [string]$ff='ffmpeg.exe')
$ErrorActionPreference='Stop'
$sc=(Resolve-Path -LiteralPath $SourceDirectory).Path
$d=(New-Item -ItemType Directory -Force $OutputDirectory).FullName
foreach($format in "1920:1080:60","2880:810:60","1920:1080:30","2880:810:30"){
$width,$height,$fps=$format.Split(':');$name="Horizon-$($width)x$height-$fps.mp4"; $source=if($width -eq '1920'){'Horizon-4K-3840x2160-60.mp4'}else{'Horizon-Panorama-3840x1080-60.mp4'}
& $ff -nostdin -loglevel error -stream_loop 1 -threads 4 -i "$sc/$source" -t 25 -filter_threads 3 -vf "fps=$fps,scale=$($width):$($height):flags=lanczos,format=yuv420p" -an -map_metadata -1 -c:v libx264 -preset veryfast -threads 5 -crf 13 -x264-params "ref=2:bframes=2:aq-mode=3:aq-strength=.74" -g $fps -profile:v high -color_primaries bt709 -colorspace bt709 -color_trc bt709 -movflags +faststart -metadata "title=TaktDex / Horizon" "$d/$name"
if($LASTEXITCODE){throw "encoding $name"}
"$name $((Get-Item "$d/$name").Length) $((Get-FileHash "$d/$name").Hash)"
}
foreach($format in "3840x2160","3840x1080"){
$name="Horizon-$format-60.mp4"; $source=if($format -eq '3840x2160'){'Horizon-4K-3840x2160-60.mp4'}else{'Horizon-Panorama-3840x1080-60.mp4'}
& $ff -nostdin -loglevel error -stream_loop 1 -i "$sc/$source" -t 25 -map 0:v:0 -an -c copy -movflags +faststart "$d/$name"
if($LASTEXITCODE){throw "encoding $name"}
"$name $((Get-Item "$d/$name").Length) $((Get-FileHash "$d/$name").Hash)"
}
