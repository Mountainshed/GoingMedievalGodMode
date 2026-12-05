# BepInEx for Going Medieval: A Friendly Beginner's Guide

Never modded a game before? You're in the right place. Setting up BepInEx comes down to downloading a zip file and dragging what's inside it into a folder. There's no coding and no complicated setup, and most people are done in about five minutes.

You only have to do it once. After that, adding a mod is usually just copying a file.

## What BepInEx Is and Why It Matters for Going Medieval

**BepInEx is a small, free mod loader.** It works with games made in the Unity engine, and Going Medieval is one of them. When you start the game, BepInEx starts alongside it and loads any mods you've added.

It doesn't overwrite or permanently change the game's original files. It sits next to them, which makes it a safe thing to try: if you ever change your mind, you can take it back out.

**Why would you want it?** Going Medieval already supports Steam Workshop mods, and those are great for adding items or changing numbers like costs and build times. They can't add new code to the game, though, and that's where BepInEx comes in. It makes room for things like:

- Quality-of-life features the game doesn't have
- New mechanics
- New windows, buttons, and hotkeys

My God Mode and Sidearms mods both rely on it.

Once BepInEx is set up, it works for other BepInEx 5 mods for Going Medieval too. You won't need to install it again for each one.

## Where to Download It

Get it from the official page:

https://github.com/BepInEx/BepInEx/releases

You'll see a long list of files there. Don't worry, you only need one of them:

- **Download this:** the latest stable BepInEx 5 file for 64-bit Windows, named `BepInEx_win_x64_5.4.x.x.zip`. The x's are just version numbers, so yours will have digits there.
- **Skip these:** anything labelled BepInEx 6, Pre-release, or Bleeding Edge. Mods made for BepInEx 5 generally won't work with them.
- **Also skip:** files with `x86`, `linux`, or `macos` in the name.

If a BepInEx 6 pre-release is at the top of the page, scroll down until you reach the newest release starting with 5.4. The files are under **Assets**, which you may need to click to open.

## Step-by-Step Installation

Close Going Medieval first, then take these one at a time.

### Step 1: Download the zip

Download the latest stable BepInEx 5 `win_x64` zip from the official page in the section above.

### Step 2: Open your Going Medieval folder

The quickest way is through Steam:

1. Right-click **Going Medieval** in your Steam library.
2. Choose **Manage**, then **Browse local files**.

The folder that opens is the one you want. You should see `Going Medieval.exe` in it.

### Step 3: Extract the zip into that folder

1. Open the zip you downloaded.
2. Select everything inside it.
3. Drag it all into the Going Medieval folder.

If Windows asks for permission, that's normal for games stored in Program Files. Click **Continue**.

When you're done, these should all be side by side:

- `Going Medieval.exe`
- `winhttp.dll`
- the `BepInEx` folder

The most common mistake is ending up with an extra folder, such as `BepInEx_win_x64_5.4.x.x`, with everything tucked inside it. If that happens, just move its contents up one level.

Windows sometimes hides file endings, so you might see `winhttp` instead of `winhttp.dll`. It's the same file.

### Step 4: Start the game once, then close it

Launch Going Medieval, wait for the main menu, and quit. On this first launch, BepInEx creates its `plugins` and `config` folders for you.

That's BepInEx installed. The hard part is over, and it wasn't very hard!

### Step 5: Add your mods

Put your mods' `.dll` files into:

`Going Medieval\BepInEx\plugins`

If a mod comes with its own folder, keep it together and put the whole folder in there.

**Installing a BepInEx mod from the Steam Workshop?** Subscribing downloads the mod, but Steam can't put it into the `plugins` folder for you. Check that mod's description for its last step. God Mode, for example, includes an installer you double-click.

Mods run code on your computer, so stick to sources and authors you trust, just as you would with any other download.

## How to Run It Once Your Mods Are Installed

There's nothing extra to run. No separate launcher, no script, and no extra step to remember.

Start Going Medieval the way you always do, through Steam or your usual shortcut. BepInEx loads everything in the background.

**To check that it's working:**

- Look for a file named `LogOutput.log` in the `BepInEx` folder. If its date matches your last launch, BepInEx is running.
- Open that file in Notepad and look for a line that says `Loading` followed by your mod's name.
- Or just check in game. For example, God Mode adds a button to the screen once you've loaded a colony.

**If something isn't working:**

- **No log file?** Check that `winhttp.dll` is right next to `Going Medieval.exe`.
- **There's a log, but no mod?** Check that the mod's `.dll` is inside `BepInEx\plugins`.
- **A mod stopped working after a game update?** See if its author has posted a new version.
- **Want to turn BepInEx off?** Close the game and move `winhttp.dll` out of the game folder. Put it back to turn it on again.

Backing up any save you care about before trying a new mod is always a good habit.

## Thank You to the BepInEx Developers

A sincere thank you to the BepInEx team and everyone who has contributed to it. They build and maintain this tool and share it with the gaming community as free, open-source software.

Mods like mine, and the modding scenes around so many other Unity games, wouldn't be possible without their hard work. If you enjoy what modding adds to your games, they deserve a big part of the credit. Thank you!
