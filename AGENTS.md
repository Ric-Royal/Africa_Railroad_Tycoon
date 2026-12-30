# Africa by Rail development

Use E:\Africa_Railroad_Tycoon as the working directory for this game. Keep all game development, downloads, installations, exports, packages, updates, screenshots and temporary files on E. The old D paths and Windows game profile are compatibility links. Do not use them as workspace roots.

In a PowerShell process run `. .\tools\Environment.ps1` before development commands to use the E-local SDK, caches and temporary folders. Use the portable editor in .build and build releases with tools\Build-Windows.ps1. If E is unavailable, stop the build and report it.

Keep play\Saves intact across releases. Never copy release files over user saves or delete player progress. Use the game's isolated test mode for verification.
