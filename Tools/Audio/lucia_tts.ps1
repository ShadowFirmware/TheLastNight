# Raw voice lines for Lucía, spoken by the Windows Spanish (Mexico) voice "Sabina".
# Usage: powershell -ExecutionPolicy Bypass -File Tools/Audio/lucia_tts.ps1
# Writes Tools/Audio/Voces_TTS_provisionales/tts_raw/<name>.wav; lucia_voices.py turns them into a little girl's voice
# (Tools/Audio/Voces_TTS_provisionales/procesadas). LOCAL PLACEHOLDERS ONLY: the Windows voice has no clear license for a
# game, so these never go into the game or the repo (.gitignore). Real recordings go in Assets/Resources/Voces/Lucia.
$ErrorActionPreference = "Stop"
Add-Type -AssemblyName System.Speech
$out = Join-Path $PSScriptRoot "Voces_TTS_provisionales/tts_raw"
New-Item -ItemType Directory -Force $out | Out-Null

# name = text  ("Tomi" is how a Spanish voice says the nickname Tommy)
$lines = [ordered]@{
    "saludo_hola"    = "Hola, Tomi."
    "saludo_volviste"= "Tomi... volviste."
    "jugar_1"        = "Tomi, hay que jugar."
    "jugar_2"        = "¿Jugamos a las escondidas?"
    "jugar_3"        = "Uno, dos, tres... ¡ya voy!"
    "jugar_4"        = "Te toca contar, Tomi."
    "ver_1"          = "Te estoy viendo, Tomi."
    "ver_2"          = "Ya te encontré."
    "donde"          = "¿Tomi? ¿Dónde estás?"
    "frio"           = "Tomi... tengo frío."
    "agua"           = "¿Por qué me dejaste en el agua?"
    "papa"           = "Papá dice que ya no estoy enferma."
    "juguete"        = "Encontré tu juguete."
    "no_te_vayas"    = "No te vayas otra vez."
}

$synth = New-Object System.Speech.Synthesis.SpeechSynthesizer
$synth.SelectVoice("Microsoft Sabina Desktop")
$synth.Rate = -2          # slower: the processing speeds it up again
$synth.Volume = 100
$format = New-Object System.Speech.AudioFormat.SpeechAudioFormatInfo(44100, [System.Speech.AudioFormat.AudioBitsPerSample]::Sixteen, [System.Speech.AudioFormat.AudioChannel]::Mono)
foreach ($name in $lines.Keys) {
    $path = Join-Path $out "$name.wav"
    $synth.SetOutputToWaveFile($path, $format)
    $synth.Speak($lines[$name])
    $synth.SetOutputToNull()
    Write-Output "TTS $name"
}
$synth.Dispose()
