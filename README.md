<div align="center">
  <img src="docs/mark.svg" alt="" width="66" height="66">
  <h1>Parallel</h1>
  <p>Keep multiple ChatGPT and Claude desktop accounts open side by side.</p>
  <a href="https://github.com/loganrhea795-collab/parallel/releases/latest/download/Parallel.exe"><img src="docs/download.svg" alt="Download Parallel.exe for Windows x64" width="266" height="48"></a>
  <p><sub>Windows x64 · Single EXE · No installer · Unsigned</sub></p>
  <p><a href="https://github.com/loganrhea795-collab/parallel/releases/latest">Release notes and SHA-256</a> &nbsp;·&nbsp; <a href="#quick-start">Quick start</a> &nbsp;·&nbsp; <a href="docs/BUILD.md">Build from source</a></p>
</div>

![Parallel showing two ChatGPT and two Claude desktop profiles open at once](docs/sessions.png)

## Quick start

1. Install the Windows desktop app for each service you want to use. Parallel launches the installed clients. It does not bundle ChatGPT or Claude.
2. [Download Parallel.exe](https://github.com/loganrhea795-collab/parallel/releases/latest/download/Parallel.exe) and double-click it. The launcher is unsigned, so Windows may display a warning. You can [verify the download](#verify-the-download) before running it.
3. Click **Open** on **ChatGPT 1** or **Claude 1**. Finish signing in through the official app. If a browser opens, check which account it offers.
4. Open the second profile and choose your other account. Use **Tile windows** to arrange the open sessions on the current screen.

Your regular shortcuts still launch your usual profiles. Parallel starts only when you open it. Closing Parallel leaves the desktop clients running. Use each app’s **Quit** command to stop it.

<details>
<summary><b>Add, rename, or archive a session</b></summary>

Choose **New session**, pick a desktop app, and give the profile a name like “Personal” or “Studio”. Creating a profile does not launch it. Click **Open** when you’re ready.

![Creating a new Claude profile in Parallel](docs/new-session.png)

Use the **⋯** menu to rename a session or archive it after quitting that instance. **Archived** lets you restore it. Archiving keeps the local data and login. Sign out inside the desktop app first if you want to end a login.

</details>

## Compatibility

Parallel targets 64-bit Windows with .NET Framework 4.8 and the Microsoft Edge WebView2 Runtime. WebView2 displays the launcher. The sessions run in the installed desktop clients.

| Desktop app | Windows package tested | Version tested |
| --- | --- | --- |
| ChatGPT | `OpenAI.Codex_2p2nqsd0c76g0` | 26.1123.13983.0 |
| Claude | `Claude_pzs8sxrjxfjjc` | 19.39161.4.0 |

**What was tested** — Two windows of each app ran simultaneously with four separate cookie stores. The launcher reconnected to those processes using saved session identities. Live account sign-in and login persistence across updates remain unverified.

Parallel relies on app-specific profile options that may change. Other package variants may be unavailable. Check the account shown in each window before entering sensitive information.

## Privacy and storage

- Each session has a dedicated folder under `%LOCALAPPDATA%\ParallelSessions\profiles`. Session names and process identifiers are stored locally in `sessions.json`.
- Sign in through the official clients. Parallel does not request passwords, read chats, or transfer conversations between accounts.
- All sessions run as the same Windows user and can access the same files. A profile is not a security sandbox.
- To uninstall the launcher, close Parallel and delete the EXE. This leaves saved profiles on your PC. To erase them too, sign out, quit the extra client instances, and remove only `%LOCALAPPDATA%\ParallelSessions`. This permanently removes Parallel’s saved profiles.

## Verify the download

Open PowerShell in your download folder and run the following command.

```powershell
Get-FileHash .\Parallel.exe -Algorithm SHA256
```

Compare the output with `Parallel.exe.sha256` on the [same release](https://github.com/loganrhea795-collab/parallel/releases/latest). A match confirms that the files are identical. It does not establish publisher identity.

## Troubleshooting

| Symptom | What to try |
| --- | --- |
| The app is missing or unsupported | Check the package and version against the table above. Update the desktop app, then restart Parallel. |
| An account chooser suggests your usual account | Finish one sign-in at a time. Choose the intended account in the official sign-in flow. |
| A session says **In tray** | Click **Show** or open it from the Windows system tray. Quit that instance to close it fully. |
| **Tile windows** is disabled | Open at least two profiles through Parallel. Ordinary windows are excluded. |

[Report an issue](https://github.com/loganrhea795-collab/parallel/issues/new) with the Windows version, app versions, and steps to reproduce. Leave out account details, profile folders, tokens, and private chats.

---

Parallel is an independent project by [loganrhea795-collab](https://github.com/loganrhea795-collab). It is unaffiliated with OpenAI and Anthropic. [Third-party credits and notices](docs/NOTICES.md).
