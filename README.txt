THE GOOGLE RACE — COLLEGE TECH FEST
=================================

QUICK START (Windows 10/11)
1. Extract the whole zip to a folder.
2. Double-click START-RACE.bat.
3. Open http://localhost:8080 in a browser on the organizer's laptop.
4. Open Organizer and enter the private organizer key printed in the server console.
5. For players, share the LAN URL displayed in that console (for example,
   http://192.168.1.20:8080). All participants should be on the same Wi-Fi
   or hotspot, with internet access for Google Search. If Windows Firewall
   prompts, allow on the private network only. Some campus networks isolate
   devices; use a hotspot/private network if necessary.
6. Participants register before you click Start race. Set 5–60 minutes.
7. Project the leaderboard (open another tab at the same URL, select Leaderboard).
8. At expiry, or when you click Finish race, export results as CSV.
9. Keep the server window open throughout. Closing it stops the site.

No Node.js, Git, Python, account, or paid hosting is required.
The server uses Windows PowerShell 5.1 and the included .NET Framework.

COMPETITION
12 challenges, 3 rounds, 25 minutes by default.
Each correct answer earns 10 points and unlocks the next question.
Incorrect guesses have a 3-second cooldown. No skipping.
Rank by number solved, earlier time of most recent correct answer,
then fewer wrong guesses. A completed team is ranked by completion time.
Google Search, Maps, Lens allowed; AI assistants prohibited by event rules.
The website cannot prove which external sites participants use: supervise.

DATA AND SECURITY
Teams use a generated private key stored in their browser. "Copy team key"
allows them to reconnect if switching devices; don't share it with rivals.
The server saves game data to race-data.json in the extracted folder.
The answer key stays server-side. The site is intended for a trusted LAN
and uses plain HTTP. Do not expose the port publicly; do not collect
sensitive personal information. Keep the organizer key private. It rotates
when the server restarts. Use Reset event to clear the recorded teams.
An online QR generator library loads only if Generate QR is selected;
if unavailable, use the displayed LAN join link instead.

LIMITATIONS
This is a locally hosted LAN event, not a public internet deployment.
Performance depends on the host PC and network; test with actual participants
before the event. The default questions and image files are bundled.
To change questions, edit the RaceQuestion array in RaceServer.cs and reset
the event before restarting the server. Do not send that source to players.

IMAGE CREDITS
See credits.html for original authors, licenses, and links.
