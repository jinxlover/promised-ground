# Playable build: the DEVELOPER panel (F12)

**State: rules side being built.** Branch `play/dev`, copy `E:\Dirtside-data\wt\play-dev`. It has the window, balance and orders parts merged in.

Plan: cheats go through one recorded door (`Dirtside.Sim/Cheats.cs`, `BattleSim.Cheats.cs`); the window keeps a recording of every order, cheat and changed number with its tick (`Play/BattleTape.cs`); logs and problem reports live in `%APPDATA%\Dirtside`.
