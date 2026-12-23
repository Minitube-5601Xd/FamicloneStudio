param([string]$dir)
Add-Type -AssemblyName System.Speech
$ci=[System.Globalization.CultureInfo]"en-GB"; $r=New-Object System.Speech.Recognition.SpeechRecognitionEngine($ci)
$c=New-Object System.Speech.Recognition.Choices(,[string[]]("one","two","three","four","five","six","seven","eight","nine","ten")); $gb=New-Object System.Speech.Recognition.GrammarBuilder; $gb.Culture=$ci; $gb.Append($c)
$r.LoadGrammar((New-Object System.Speech.Recognition.Grammar($gb))); try { $r.UpdateRecognizerSetting("CFGConfidenceRejectionThreshold",0) } catch {}
1..6 | % { $r.SetInputToWaveFile("$dir\$_.wav"); $x=$r.Recognize(); if ($x) { "$_ -> $($x.Text) ($([math]::Round($x.Confidence,2)))" } else { "$_ -> nothing" }; $r.SetInputToNull() }
