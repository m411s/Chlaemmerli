# AppImage-Laufzeit

`runtime-x86_64` ist die offizielle AppImage-Typ-2-Laufzeit aus [AppImage/type2-runtime](https://github.com/AppImage/type2-runtime), Release `continuous`, heruntergeladen am 3. Dezember 2026. Lizenz: MIT, siehe [LICENSE-type2-runtime.txt](LICENSE-type2-runtime.txt).

`Publish.ps1` prüft vor jedem Build die SHA-256-Prüfsumme aus `runtime-x86_64.sha256`. Das AppImage entsteht ohne Linux-Werkzeuge: [AppImageBuilder](../AppImageBuilder/Program.cs) schreibt das AppDir als SquashFS-Image (zlib) und hängt es an die Laufzeit an.

Neue Laufzeit übernehmen:

```powershell
Invoke-WebRequest https://github.com/AppImage/type2-runtime/releases/download/continuous/runtime-x86_64 -OutFile .\build\appimage\runtime-x86_64
(Get-FileHash .\build\appimage\runtime-x86_64).Hash.ToLowerInvariant() + '  runtime-x86_64' | Set-Content .\build\appimage\runtime-x86_64.sha256 -NoNewline
```

Danach das AppImage unter Linux starten und prüfen.