# Digit accuracy of a folder of WAV files named v<voice>-<word>_<word>_<word>_<word>.wav
param([string[]]$dirs)
Add-Type -AssemblyName System.Speech
$es = "uno","dos","tres","cuatro","cinco","seis","siete","ocho","nueve","diez"; $en = "one","two","three","four","five","six","seven","eight","nine","ten"
foreach ($dir in $dirs) {
$eng = @{}
foreach ($cult in "en-GB","es-ES") {
  $ci = [System.Globalization.CultureInfo]$cult; $r = New-Object System.Speech.Recognition.SpeechRecognitionEngine($ci); $w = if ($cult -like "es*") { $es } else { $en }
  $c = New-Object System.Speech.Recognition.Choices(,[string[]]$w); $gb = New-Object System.Speech.Recognition.GrammarBuilder; $gb.Culture = $ci; $gb.Append($c, 4, 4)
  $r.LoadGrammar((New-Object System.Speech.Recognition.Grammar($gb))); try { $r.UpdateRecognizerSetting("CFGConfidenceRejectionThreshold", 0) } catch {}; $r.EndSilenceTimeout = [TimeSpan]::FromSeconds(1.2); $r.BabbleTimeout = [TimeSpan]::Zero; $r.InitialSilenceTimeout = [TimeSpan]::Zero; $eng[$cult] = $r }
 $ok = 0; $n = 0; $conf = 0; $k = 0; $miss = @()
  foreach ($f in Get-ChildItem "$dir\*.wav") {
    $want = ($f.BaseName -replace "^v\d-", "").Split("_"); $r = if ($f.Name -like "v2*") { $eng["es-ES"] } else { $eng["en-GB"] }
    $x = $null; try { $r.SetInputToWaveFile($f.FullName); $x = $r.Recognize() } catch {}; $r.SetInputToNull()
    $got = if ($x) { $x.Text.Split(" ") } else { @() }; $n += 4; $k++; if ($x) { $conf += $x.Confidence }
    for ($i = 0; $i -lt 4; $i++) { if ($i -lt $got.Count -and $got[$i] -eq $want[$i]) { $ok++ } }
    if (($got -join "_") -ne ($want -join "_")) { $miss += ($want -join " ") + " -> " + ($got -join " ") } }
  $eng.Values | ForEach-Object { $_.Dispose() }
  "{0} : {1} of {2} digits right, mean confidence {3:0.00}" -f (Split-Path $dir -Leaf), $ok, $n, ($conf / $k); if ($env:MISS) { $miss | ForEach-Object { "      $_" } } }
