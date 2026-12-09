# JPG Counter (JPG-Zaehler)

A very simple JPG and image counter for Windows.

## About

I made this for my internship at a camera store. We used it for counting images for customers, and for us when we scan slides and organize them in one folder to get the end price. Sadly we are closing the store, so it is not needed anymore.


## What it does

- Counts `.jpg`, `.jpeg`, `.png`, `.bmp`, plus a dropdown list with popular image and camera formats (like `.webp`, `.gif`, `.heic`, `.tif`, `.raw`, `.cr2`, `.nef`, `.arw`, `.dng`) or any custom extension you type in
- Counts inside subfolders too (can be switched on or off)
- Shows total image count, total size, and how many images are in each folder
- Double-click a folder row to open it in Windows Explorer
- Lets you copy the result or save the table as a CSV file
- Supports English and German, plus light and dark mode
- Lets you drag and drop a folder into the window

## How to run

Double-click `JPG-Zaehler.bat`.

If `JPG-Zaehler.exe` is not built yet, `JPG-Zaehler.bat` compiles it automatically using the .NET Framework compiler that comes with Windows 10 and Windows 11. Nothing extra needs to be installed.

You can also run `build.bat` anytime to rebuild `JPG-Zaehler.exe` from the files in `src/`.

## Author

Made by Aboodi.
