# Build Parallel

Use x64 Windows with Windows PowerShell 5.1 or PowerShell 7, an x64 .NET SDK in its standard installation directory, .NET Framework 4.8, and the Microsoft Edge WebView2 Runtime. The release was built with SDK 11.0.100. The compiler targets .NET Framework, so end users do not need the SDK.

Download the repository source and extract it. From its root directory, run the following command.

```powershell
.\build.ps1
```

The build downloads Microsoft.Web.WebView2 1.0.4402.50 from NuGet, checks the pinned SHA-256, and embeds the native loader, managed libraries, local interface, and notices. The two release files are `build\Parallel.exe` and `build\Parallel.exe.sha256`. No npm install or frontend compilation is required.

## Tests

```powershell
.\build.ps1 -QA
```

The launcher test checks filtering, profile creation, renaming, archiving, restoration, list layout, and tiling geometry. Screenshots and the test log are written to `build\parallel-test-data`.

The optional integration check requires both compatible desktop apps to be installed.

```powershell
.\build.ps1 -NativeTest
```

This check starts two extra instances of each app using test profiles, checks separate windows and cookie store paths, reloads the session list to test reconnection, then closes its test processes. Leave these test windows signed out. The test can leave several hundred MB of local app data under the ignored build directory.

## Source map

| File | Responsibility |
| --- | --- |
| [Host.cs](../src/Host.cs) | Windows entry point, embedded resources, and local WebView2 launcher |
| [Native.cs](../src/Native.cs) | Package lookup, per-process profile options, window focus and tiling |
| [Sessions.cs](../src/Sessions.cs) | Profile names, saved process identities, and launcher actions |
| [QA.cs](../src/QA.cs) | Test-only code excluded from the release |
| [ui](../src/ui/) | HTML, CSS, JavaScript, typeface, and license notices |

Profile paths are assigned to the child process only. Parallel passes a dedicated user data directory plus app-specific environment variables. It checks for the expected profile option in the installed application resources before launching. This compatibility check cannot guarantee that future client versions will still honor those options.
