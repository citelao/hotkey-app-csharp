# Hotkey App (C#)

A simple C# app that registers **global hotkeys**.

Note that the Win32 part of the app is not necessary; is purely decorative.

## Usage

```powershell
# Build & run; logs to the console.
dotnet run
```

## Features

* **Supports weird hotkeys**, including ones with only modifier keys.

* **Eats keydowns & keyups (semi-?)properly**: attempts to eat the final key for each shortcut. This prevents apps from double-recieving keypresses.

## TODO

* [x] **Actually eat the keypresses**: right now, we just log them to console. We should eat the keypresses (and the subsequent keyups! Very important as you lift the other keys!) by returning non-zero in our keyhook.

* [ ] **`O(1)` hotkey detection**: right now, we do an `O(n)`-ish loop every keypress, for all `n` registered hotkeys. This can be `O(1)` if we pre-parse all hotkeys to create a map of keys to applicable hotkeys. Since this code runs on every keydown, this would be useful.
 