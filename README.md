# Automated Work Scheduler

A RimWorld 1.7 mod that sets your colonists' Work tab priorities from what the colony needs right now.

[Get it on the Steam Workshop](https://steamcommunity.com/sharedfiles/filedetails/?id=3864610250). It requires Harmony.

## What it does

- Watches for fires, bleeding colonists, ripe crops, low meals, waiting bills, repairs and more.
- Gives every active job a main worker, then adds helpers when a job gets busy.
- Lets you pin a priority with a middle-click, or take any colonist out of automation.
- Explains in the Work tab why each priority was chosen.

See [CHANGELOG.md](CHANGELOG.md) for release history.

## Reporting a problem

Open an issue and include your mod list, what you expected, what happened and your `Player.log`.

## Building from source

You need the .NET 10 SDK.

```powershell
dotnet build Source/AutoWorkScheduler -c Release
```

```powershell
dotnet run --project Tests/AutoWorkScheduler.Tests -c Release
```

`Mod/` is the folder players install. The build writes into `Mod/1.7/Assemblies/`.

## AI disclosure

Google's Gemini built the earlier versions of this mod, and Anthropic's Claude did later work on it. AI tools assisted with code development, optimization, documentation and artwork. All features, balance tuning and in-game testing were directed and verified by the author.

## License

[MIT](LICENSE)
