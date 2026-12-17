# SpinDesk

SpinDesk is a Windows companion for the roulette table in ROB RUN. It reads visible game pixels, records spins and shows a compact overlay with your round-start balance and a suggested play. It doesn't inject code, read game memory, click the table or place bets.

**[Download SpinDesk for Windows](https://github.com/chxrry02/SpinDesk/releases/latest/download/SpinDesk-Windows.zip)** · [Releases](https://github.com/chxrry02/SpinDesk/releases)

## First game

1. Download the Windows ZIP and **extract all** into a writable folder. Keep the empty Data folder beside SpinDesk.exe.
2. Run SpinDesk.exe on Windows 10 or 11. This is an unsigned community build. You can also build it from source below.
3. Open ROB RUN on your primary monitor. A full-screen 16:9 view with the timer and chip tray visible works best.
4. Click **Show overlay**, then click back into ROB RUN. Capture starts automatically while the game is in front. **Minimize** keeps tracking in the background. **Expand** returns to the dashboard.
5. Check the first few readings against the table. Use **History** to correct missed or misread spins. Choose **New board** when you change tables or return after missing spins.

## Reading the overlay

The number on the left is the last recorded result. The reader prioritizes the diamond above the wheel and uses the gold marker as a fallback. The balance comes from the chip tray near the start of betting and stays fixed for that round. The yellow payout line records gross returns separately.

Use the style dropdown to switch strategies. **Color Double** changes sides after a three-color streak. **Martingale** stays on red or black. Select either, then reopen the menu and choose **Starting bet**. The app scores suggested bets virtually. If you skip a bet, reset the progression in Overview.

The dashboard compares strategies on recorded boards. Simulated results and streaks don't predict independent spins. Doubling can exhaust your chips or exceed the $200K tile limit. Check the game's rules before using an overlay.

## Troubleshooting

- **Focus Rob Run** — Click back into the game after interacting with the overlay. The active window title must be ROB RUN.
- **Checking balance** — Wait for the betting countdown with the chip tray visible. Use **Edit** for a manual balance if recognition fails.
- **Missing results** — Check the primary display, game resolution and Windows OCR language support. Avoid covering the winning number. Check Data/reader-error.txt for recent reader errors.
- **No suggestion** — Check the warm-up, reserve, chip denominations and tile limit. Some strategies intentionally skip spins.

## Privacy

The tracker processes the primary screen locally. Normal tracking does not save screen images. Spin history, payouts and diagnostic errors stay in Data. Share the release ZIP instead of your used app folder to keep your results private.

## Build from source

On Windows, install .NET Framework 4.8 and Windows SDK 10.0.26100.0. The build script uses the Framework64 C# compiler and the SDK's Windows.winmd. Adjust the metadata path in Source/build.ps1 if your SDK is installed elsewhere.

From the repository root in PowerShell, run

```powershell
& .\Source\build.ps1
Set-Location ..
.\SpinDesk.exe test | Out-Null
Get-Content .\test.log -Tail 1
```

The script changes the working directory to Source. The test suite should end with `Analytics and storage PASS`. Screenshot-based checks require your own game screenshots.
