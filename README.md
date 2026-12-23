**Cat Ear Scratches 1.0.2**

I made this small thing that lets you scratch your bot's cat ears. She smiles, purrs, rubs her head against your hand and closes her eyes now and then.

It's made for My Dystopian Robot Girlfriend 0.98.2, Windows PC version. It won't work on Android or in the browser. If you play 0.97.12, use version 1.0.1.

**How to use it**

Put cat ears on your bot and interact with your bot. Now you are able to scratch your bot's cat ears. After 3 seconds (Can be changed in a config file) your bot will start purring and pushing its head into your hand.

When cuddling (sleeping with the bot), only her left ear works.

**How to install it**

This is not a regular mod, so don't add it through the Mods menu. It runs on BepInEx, which is already in the "full" archive. On GitHub you can find it under Releases.

1. Back up your saves first, just in case: Main menu, Load, to file.
2. Extract everything from the "full" archive into the game folder, next to My Dystopian Robot Girlfriend.exe.
3. Start the game and wait. The first start takes a few minutes, needs internet and shows a black window. That's just BepInEx getting ready.

If you already have BepInEx 6 for IL2CPP (build 794 or newer), you only need one file from the archive: BepInEx/plugins/CatEarScratches.dll. Put it in the same folder in your game. BepInEx 5 won't work.

**Settings**

After the first start you'll find the file mdrg.catearscratches.cfg in BepInEx/config. Open it in Notepad, every setting there has a short explanation. For example, if the purring is too quiet, raise Volume. Restart the game after you change something.

**Language**

The hint over the ears is in Russian if your game is in Russian. For any other language it's in English.

**Does it touch my saves?**

It doesn't edit them. For the game, scratching an ear is the same as a normal head pat.

**How to remove it**

Delete BepInEx/plugins/CatEarScratches.dll.

If you want to remove BepInEx too, delete the BepInEx and dotnet folders and these files: winhttp.dll, doorstop_config.ini, .doorstop_version, changelog.txt.

**If it stops working**

A game update can break it. Send me the file BepInEx/LogOutput.log and I'll take a look.

**How to build it yourself**

You need the source code, the .NET SDK (6 or newer) and the game with BepInEx that was started at least once.

1. Create a folder called mods in the game folder and extract the source there. On GitHub press Code, then Download ZIP.
2. Close the game.
3. Open a terminal in the plugin folder and run: dotnet build -c Release

The new DLL goes to BepInEx/plugins by itself.

If you want to read the code, start with Plugin.cs (settings), then Hooks.cs (where the mod connects to the game) and EarScratching.cs (everything that happens on screen).

**License**

MIT. Use the code however you like, just keep my name in it. The purring sound is not mine, so the license doesn't cover it.

**Credits**

BepInEx 6.0.0-be.794 is in the "full" archive, I didn't change anything in it. It's licensed under LGPL-2.1. Source code: github.com/BepInEx/BepInEx. Official builds: builds.bepinex.dev

The purring is "Cat Purr - Sound Effect for editing" from the Sound Library channel on YouTube, free to use. I made it a bit lower and softer and looped it.
