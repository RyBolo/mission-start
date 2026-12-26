# Fix a problem

## Installing

**Windows says it protected your PC, or asks if you trust the file.**
Files from the internet get this warning. Click **More info**, then **Run anyway**. You can read
`install.cmd`, `install.ps1` and `src` first. They are plain text.

**The window says the .NET Framework 4 compiler was not found.**
The compiler normally comes with Windows 10 and 11. Install the current .NET Framework from Microsoft,
then try again.

**The window says the build failed.**
Nothing was added to start-up. The lines above it name the file and line. If you changed a file, check
your last edit. If you did not, download the ZIP again and unzip all of it before you run `install.cmd`.

**Your antivirus blocks it.**
It is a new program without a signature, set to run at sign-in, so some antivirus programs are wary of
it. Read what the warning says before you allow anything, and only install it from this repository.

## It does not play

**It does not play at all.** Check these in order:

1. Open the Windows **Settings** app, search for **Animation effects**, and make sure it is on. The
   program follows that switch.
2. Open Task Manager, then **Startup apps**, and make sure **BetterStartup** is enabled.
3. Press Windows + R, type `shell:startup` and press Enter. There should be a `BetterStartup` shortcut.
   Double-click it to play it now.
4. Run `install.cmd` again.

**It plays when I double-click it, but not at sign-in.**
It plays when you sign in, not when the PC wakes from sleep. Sign out and back in to test it.

**It plays a few seconds late.**
Windows holds start-up programs back until the desktop has loaded. That wait is up to Windows.

## It looks or sounds wrong

**There is no sound.**
You may have answered `n` when you installed. Run `install.cmd` again and press Enter at the question.
The sound is quiet on purpose, so check your volume too.

**It is on the wrong screen.**
It plays on the main one. To pick another, open **Settings**, then **System**, then **Display**.

**It is jerky.**
The PC is busy just after you sign in. Play it from the shortcut a minute later to compare. It skips
ahead when it falls behind, so it still ends on time.

**The line under the title is amber.**
Your Windows drive is under 10% free. That is a real warning.

**It says `ONLINE` but I have no internet.**
That word is part of the show. It does not check your connection.

**It stays on the screen.**
It should close itself after 10 seconds, whatever goes wrong. If it does not, press Ctrl + Shift + Esc,
pick **BetterStartup** and click **End task**.

## Get the error message

If it closes at once or the installer says it did not play properly, open **Command Prompt** and run
this:

```
"%LOCALAPPDATA%\BetterStartup\BetterStartup.exe" 2> "%USERPROFILE%\Desktop\betterstartup-error.txt"
```

It puts a text file on your desktop with the reason. The file is empty if nothing went wrong.

## Remove it by hand

If `uninstall.cmd` does not work, delete these two things:

1. The `BetterStartup` shortcut. Press Windows + R and type `shell:startup` to find it.
2. The folder `%LOCALAPPDATA%\BetterStartup`. Paste that into the File Explorer address bar.
