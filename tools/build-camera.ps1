param([Parameter(Mandatory)][string]$Out)
$ErrorActionPreference='Stop'
$sysroot=(& rustc --print sysroot)
$hostName=((& rustc -vV) -match '^host: ') -replace '^host: ',''
$linker=Join-Path $sysroot "lib/rustlib/$hostName/bin/rust-lld.exe"
$targets=@{'armeabi-v7a'='armv7-linux-androideabi';'arm64-v8a'='aarch64-linux-android';'x86'='i686-linux-android';'x86_64'='x86_64-linux-android'}
foreach($abi in $targets.Keys){
    $dir=New-Item -ItemType Directory -Force (Join-Path $Out $abi)
    & rustc "$PSScriptRoot/../native/camera.rs" --edition=2021 --target $targets[$abi] --crate-type cdylib -C panic=abort -C opt-level=3 -C lto=fat -C link-arg=--threads=1 -C strip=symbols -C "linker=$linker" -C linker-flavor=ld.lld -C link-arg=--no-undefined -C link-arg=-z -C link-arg=max-page-size=16384 -C link-arg=-soname=libtdpixels.so -o "$dir/libtdpixels.so"
    if($LASTEXITCODE){throw "Install target via rustup target add $($targets[$abi]) and check Rust build for $abi"}
}
