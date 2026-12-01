# Overview

EX exposes a small interop API for other mods: whether the game is online, and online **game modes**
Making your own state survive a rollback (variants, entities, RNG) is [TF.State](src/state/README.md)'s job

```C#
[ModImportName("TF.EX.API")]
public static class TfExAPIModImports
{
    public static Func<bool>? IsPlayingOnline;
    public static Func<Mod, string, bool, int, Func<Session, RoundLogic>, Action<RoundLogic>, string>? RegisterGameMode;
    public static Action<Mod, string>? UnregisterGameMode;
    public static Action<Mod, string, Func<byte[]>, Action<byte[]>>? RegisterGameModeStateEvents;
    public static Func<string>? NetplayGameMode;
    public static Func<RoundLogic, bool>? OnNetplayLevelLoadFinish;
}
```

Call `typeof(TfExAPIModImports).ModInterop()` from your module's `OnInitialize`. Declare only what you use

| Member                        | What it does                                                       |
| ----------------------------- | ------------------------------------------------------------------ |
| `IsPlayingOnline`             | True while EX runs a netplay session.                              |
| `RegisterGameMode`            | Adds a mode to the online lobbies. Returns its id, `ModName/name`. |
| `UnregisterGameMode`          | Removes it.                                                        |
| `RegisterGameModeStateEvents` | Your mode's rollback state                                         |
| `NetplayGameMode`             | The id of the mode EX is playing                                   |
| `OnNetplayLevelLoadFinish`    | Call it from your round logic's `OnLevelLoadFinish`                |

# Adding a game mode online

The examples come from the Respawn mode of
[BartizanMod](https://github.com/FortRise/ExampleFortRiseMod/tree/main/BartizanMod)

## 1. Register it

```C#
OnInitialize = _ =>
{
    typeof(TfExAPIModImports).ModInterop();
    typeof(TfStateAPIModImports).ModInterop();

    Respawn.NetplayId = TfExAPIModImports.RegisterGameMode?.Invoke(this, "Respawn", false, 2,
        session => new RespawnRoundLogic(session),
        roundLogic => ((RespawnRoundLogic)roundLogic).SpawnRoundPlayers());

    TfExAPIModImports.RegisterGameModeStateEvents?.Invoke(this, "Respawn", RespawnRoundLogic.SaveState, RespawnRoundLogic.LoadState);
};
```

- **name**: give it your FortRise versus mode's `Name`
- **isTeamMode**: true makes it a team mode, false a free-for-all
- **minimumPlayers**: the lobby needs at least that many players (2 minimum)
- **createRoundLogic**: your round logic, `null` plays the mode on EX's own
- **spawnPlayers**: spawns a round's players

Everyone needs your mod at the host's version

A game mode's state key shares its namespace with your variants' keys (`<modName>-<name>`) so don't give a
mode and a variant the same name

## 2. Let EX spawn the players

```C#
public override void OnLevelLoadFinish()
{
    base.OnLevelLoadFinish();

    if (TfExAPIModImports.OnNetplayLevelLoadFinish?.Invoke(this) == true)
    {
        return;
    }

    Session.CurrentLevel.Add(new VersusStart(Session));
    SpawnRoundPlayers();
}

public void SpawnRoundPlayers() => Players = SpawnPlayersFFA();
```

Offline nothing changes. Online, EX holds the first round until every peer is ready, then calls your
`spawnPlayers`.

## 3. Save what your round logic owns

TF.State already saves the level: players, corpses, arrows, pickups, scores,... Save only the fields you
added:

```C#
internal static byte[] SaveState()
{
    if ((Engine.Instance.Scene as Level)?.Session.RoundLogic is not RespawnRoundLogic roundLogic)
    {
        return [];
    }

    using var stream = new MemoryStream();
    using var writer = new BinaryWriter(stream);
    writer.Write(roundLogic.wasFinalKill);
    writer.Write(roundLogic.endDelay);
    writer.Write(roundLogic.autoReviveCounters.Length);
    foreach (var counter in roundLogic.autoReviveCounters)
    {
        writer.Write(counter);
    }
    writer.Flush();

    return stream.ToArray();
}
```

`LoadState` reads the same layout back into the current round logic

## 4. Rules

Rollback runs the same frames again, and every peer must compute the same thing

- **Timers are fields, not components** `Alarm`, `Counter`, `Tween`, coroutines and timer entities are not
  in the snapshot, use a
  `float`, tick it in `OnUpdate` with `Engine.TimeMult` and save it
- **Draw gameplay randomness inside TF.State's bracket** `new Random()` differs on each machine. Use
  `Calc.Random` between `RegisterRng` and `UnregisterRng` (in a `try`/`finally` for safety)
- **No local settings in gameplay** A per player mod option differs between peers so force one value online,
  for example when `NetplayGameMode()` is your id
- **Derive the HUD from state** HUD layer entities are not tracked, so a rollback undoes a kill but not
  your `Increase()`. Rebuild what the HUD shows from saved state
- **Your own entities** go through TF.State's `RegisterEntityStateEvents` (gameplay layer only)

## 5. Test

Use **Sync test**: open the console (²) and run `test <mode id> 0 0 42 2`, for example
`test Kha.Bartizan/Respawn 0 0 42 2` (start level, map, seed, check distance), it rolls back every
2 frames and reports the first mismatch
Also test with **Two real clients** with some latency if possible
