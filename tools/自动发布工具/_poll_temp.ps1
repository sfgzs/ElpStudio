$ErrorActionPreference = 'Continue'
[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
$token = $env:EPL_TOKEN
$h = @{ Authorization = "Bearer $token"; Accept = 'application/vnd.github+json'; 'User-Agent' = 'EplStudio-AutoPublish' }
$runId = '48213939654'
$deadline = [DateTime]::Now.AddMinutes(20)
$last = ''
while ([DateTime]::Now -lt $deadline) {
    try {
        $rel = Invoke-RestMethod -Uri 'https://api.github.com/repos/sfgzs/ElpStudio/releases/tags/v0.1.2' -Headers $h -UseBasicParsing
        if ($rel) {
            "RELEASE_OK url=$($rel.html_url) assets=$($rel.assets.Count)"
            foreach ($a in $rel.assets) { "ASSET name=$($a.name) size=$($a.size) digest=$($a.digest)" }
            exit 0
        }
    } catch { }
    try {
        $run = Invoke-RestMethod -Uri "https://api.github.com/repos/sfgzs/ElpStudio/actions/runs/$runId" -Headers $h -UseBasicParsing
        $state = "$($run.status)/$($run.conclusion)"
        if ($state -ne $last) { "RUN_STATE $state url=$($run.html_url)"; $last = $state }
        if ($run.conclusion -eq 'failure' -or $run.conclusion -eq 'cancelled' -or $run.conclusion -eq 'timed_out') {
            "RUN_FAILED url=$($run.html_url)"
            exit 2
        }
    } catch { "RUN_QUERY_ERROR=$($_.Exception.Message)" }
    Start-Sleep -Seconds 15
}
"POLL_TIMEOUT"
exit 3
