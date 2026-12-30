# Application icon

`AppIcon.png` is the user-approved AI-generated RGB keyboard artwork. `AppIcon.ico`
contains 16, 20, 24, 32, 40, 48, 64, 128 and 256 pixel RGBA frames. The executable,
main window and notification-area icon all use this asset. No external image file
is needed at runtime.

To regenerate the ICO on Windows from the approved PNG, run:

```powershell
./tools/Build-AppIcon.ps1
```

The converter only resizes/encodes the image; it does not redraw the artwork.
