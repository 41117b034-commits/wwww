param([string]$Request=$env:WUSHE_TTS_REQUEST)
$ErrorActionPreference='Stop'
$requestData=[IO.File]::ReadAllText($Request,[Text.Encoding]::UTF8)|ConvertFrom-Json
$voice=New-Object -ComObject SAPI.SpVoice
$voice.Volume=100
foreach($job in $requestData.jobs){
    $name=if($job.female){'HanhanM'}else{'ZhiweiM'}
    $token=New-Object -ComObject SAPI.SpObjectToken
    $token.SetId('HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Speech_OneCore\Voices\Tokens\MSTTS_V110_zhTW_'+$name)
    $voice.Voice=$token
    $child = $job.role -eq 'child'
    $voice.Rate=if($child){1}else{-1}
    $stream=New-Object -ComObject SAPI.SpFileStream
    $format=New-Object -ComObject SAPI.SpAudioFormat
    $format.Type=22
    $stream.Format=$format
    try {
        $stream.Open($job.path,3,$false)
        $voice.AudioOutputStream=$stream
        if($child){
            # Same Hanhan settings as the child's authored Mandarin recording.
            $words=[Security.SecurityElement]::Escape([string]$job.text)
            $null=$voice.Speak(('<pitch absmiddle="3">'+$words+'</pitch>'),8)
        }else{
            $null=$voice.Speak([string]$job.text,16)
        }
    } finally { $stream.Close(); [void][Runtime.InteropServices.Marshal]::ReleaseComObject($stream) }
}
[void][Runtime.InteropServices.Marshal]::ReleaseComObject($voice)
