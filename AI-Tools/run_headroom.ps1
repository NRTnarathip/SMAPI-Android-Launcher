Get-NetTCPConnection -LocalPort 8787 -State Listen | % { Stop-Process -Id $_.OwningProcess -Force }


$env:ANTHROPIC_TARGET_API_URL="https://opencode.ai/zen/go"
$env:OPENAI_TARGET_API_URL="https://opencode.ai/zen/go"
headroom proxy --port 8787 --anthropic-api-url https://opencode.ai/zen/go --openai-api-url https://opencode.ai/zen/go