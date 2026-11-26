# Casualties: Unknown Resprite
![Say ahhh!](banner.png)

Resprites some of [Casualties: Unknown](https://store.steampowered.com/app/4576490/Casualties_Unknown/)'s assets with a slightly cleaner and smoother art style, because why not.  
The assets are either recreations or modifications of vanilla game assets that are property of **Orsoniks** and/or **Oro Interactive**.  

## Requirements
Casualties: Unknown 1.0.2 (release) with BepInEx 5.4.23.

## Compiling
Open the project in your IDE and build in Release, or run `dotnet publish -c Release`. The game path is read from the Steam registry when the toolchain supports it, with a hardcoded fallback; pass `-p:GamePath=<path>` to override.

Copy `CUResprite.dll` and the `assets` folder into `BepInEx/plugins`.
