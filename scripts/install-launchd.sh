#!/bin/zsh
# Runs the bot in the background on macOS: starts at login, restarts if it stops.
# Uninstall: launchctl bootout gui/$(id -u)/dev.stockbot && rm ~/Library/LaunchAgents/dev.stockbot.plist
set -e
DIR="$(cd "$(dirname "$0")/.." && pwd)"
PLIST="$HOME/Library/LaunchAgents/dev.stockbot.plist"
mkdir -p "$DIR/data/logs" "$HOME/Library/LaunchAgents"
cat > "$PLIST" <<PL
<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0"><dict>
  <key>Label</key><string>dev.stockbot</string>
  <key>ProgramArguments</key><array>
    <string>$DIR/.venv/bin/python</string><string>-m</string><string>stockbot</string><string>run</string>
  </array>
  <key>WorkingDirectory</key><string>$DIR</string>
  <key>RunAtLoad</key><true/>
  <key>KeepAlive</key><true/>
  <key>ThrottleInterval</key><integer>30</integer>
  <key>StandardOutPath</key><string>$DIR/data/logs/launchd.out.log</string>
  <key>StandardErrorPath</key><string>$DIR/data/logs/launchd.err.log</string>
</dict></plist>
PL
launchctl bootout "gui/$(id -u)/dev.stockbot" 2>/dev/null || true
launchctl bootstrap "gui/$(id -u)" "$PLIST"
echo "Installed. Logs: $DIR/data/logs/"
