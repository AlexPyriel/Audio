# GDF Audio

Cue-based audio playback service for Unity: SFX pooling, music crossfade, and persisted audio settings.

Package name: `com.gdf.audio`  
Assembly name: `GDF.Audio`

## Features

- Public API: `ISfxService`, `IMusicService`, `IAudioSettingsService`.
- Cue-driven playback: pass a resolved `SfxCue` or `MusicCue` value and play. Catalog ownership and clip resolution stay in the host project.
- `SfxCue` supports clip variations, pitch randomization, mixer group routing, cooldown, max-voices, priority, spatial blend, and looping.
- Per-cue fall-off of positional sound: `Rolloff` (logarithmic or linear), `MinDistance`, `MaxDistance` and
  `DopplerLevel`, with Unity's `AudioSource` values by default; `RandomLoopStart` starts a loop at a random point of
  its clip, so copies of one loop do not sound in phase.
- `MusicCue` supports per-cue mixer group, symmetric fade-in/out, and loop control for background tracks or one-shot stingers.
- `TrackFinished` reports a track that played to its end, for a game's own playlist; `Play(cue, restart: true)`
  starts the current track again.
- Music crossfade where every track plays on its own pooled source, so a new track never cuts one that is still fading out.
- Music fades run on real time: they continue under `Time.timeScale = 0` and stay paused with `IMusicService.Pause()`.
- Every SFX `Play` returns an `SfxHandle`: stop one sound with a fade, move a loop that follows an object, or check it
  still plays. A handle of a sound that ended goes stale; calls with it do nothing.
- Per-playback arguments without allocation: `SfxPlayArgs.At(position).WithGain(0.5f).WithFadeIn(1f).Looped()`.
- A fixed pool of voices (32 by default, `WithSfxVoices`). A full pool gives a fading voice, then the least important,
  oldest one to a new sound; a sound less important than every voice does not play. Playing, moving and stopping
  allocate nothing.
- Muffle: `SetMuffle(cutoffHz, volume)` filters and quietens every cue marked `Muffled`, the playing ones and the
  ones that start later, as behind a wall or under a roof.
- World-positional SFX via `Play(cue, Vector3)`; `Play(cue)` plays in 2D.
- Looped SFX stopped by handle, by cue (`Stop(SfxCue, fadeSeconds)`) or all at once (`StopAll()`).
- Per-cue `IgnoreListenerPause`: under `AudioListener.pause`, gameplay SFX freeze while music and flagged UI SFX keep playing.
- Optional `AudioMixer` integration: cues without a mixer group play through `AudioSource.volume` directly.
- Per-bus settings (master, music, SFX) exposed through `IAudioSettingsService`, kept in `com.gdf.local-data-storage`
  or in the game's own `IAudioSettingsStore`.
- Perceptual `linear^2` volume curve applied on the playback path; stored volumes stay linear for UI sliders.
- VContainer installer; public `sealed` implementations for any other DI container.

## Requirements

- Unity `6000.0+`
- `com.gdf.local-data-storage` `6.0.0+`
- `com.cysharp.unitask`
- `jp.hadashikick.vcontainer` is required only when using the bundled installer.

## Installation (UPM via Git)

Add the package and its git-hosted dependencies to `Packages/manifest.json`. Package Manager reads only version
numbers from a package's own `dependencies`, so it cannot fetch git-hosted ones by itself; skip lines the project
already has:

```json
"com.gdf.audio": "https://github.com/AlexPyriel/Audio.git#v5.1.0",
"com.gdf.local-data-storage": "https://github.com/AlexPyriel/LocalDataStorage.git#v6.0.0",
"com.cysharp.unitask": "https://github.com/Cysharp/UniTask.git?path=src/UniTask/Assets/Plugins/UniTask#2.5.11"
```

For development tracking (not recommended for production), use `#main` instead of a tag.

You can also install it from Unity Package Manager:

- `Window -> Package Manager -> + -> Add package from git URL...`
- `https://github.com/AlexPyriel/Audio.git#v5.1.0`

## Usage

### 1. Register the package services

Install the package once at the composition root. The audio settings service depends on
`ILocalDataStorage` from `com.gdf.local-data-storage`, so register both installers in the
same scope.

```csharp
using GDF.Audio.Installers.VContainer;
using GDF.LocalDataStorage.Installers.VContainer;
using VContainer;
using VContainer.Unity;

public sealed class RootLifetimeScope : LifetimeScope
{
    protected override void Configure(IContainerBuilder builder)
    {
        new LocalDataStorageVContainerInstaller().Install(builder);
        new AudioVContainerInstaller().Install(builder);
    }
}
```

Other containers bind the public types directly; see [Using with Zenject / Reflex](#using-with-zenject--reflex).

### 2. Inject the services

```csharp
using GDF.Audio;

public sealed class GameplayPresenter
{
    private readonly ISfxService _sfx;
    private readonly IMusicService _music;
    private readonly IAudioSettingsService _settings;

    public GameplayPresenter(ISfxService sfx, IMusicService music, IAudioSettingsService settings)
    {
        _sfx = sfx;
        _music = music;
        _settings = settings;
    }
}
```

### 3. Build cues

A cue is a plain `[Serializable]` value object: `SfxCue` for sound effects, `MusicCue` for
music. The package keeps no opinion on where cues live — store them in a `ConfigRepository`
asset, a `ScriptableObject` catalog, an Addressables-backed resolver, hardcoded constants,
or anywhere else that fits the host project.

```csharp
using GDF.Audio;
using UnityEngine;

public static class GameSfx
{
    public static readonly SfxCue Click = new()
    {
        Clips = new[] { /* assigned through ScriptableObject in the host project */ },
        Volume = 1f,
        PitchRange = new Vector2(0.95f, 1.05f),
        CooldownSeconds = 0.05f,
        MaxVoices = 4,
    };

    public static readonly SfxCue EngineHum = new()
    {
        Clips = new[] { /* ... */ },
        Volume = 0.6f,
        SpatialBlend = 1f,
        Rolloff = ESfxRolloff.Linear,   // full volume within 3 m, silent beyond 30 m
        MinDistance = 3f,
        MaxDistance = 30f,
        DopplerLevel = 0f,              // a top-down camera: no pitch bend from a moving listener
        Loop = true,
        RandomLoopStart = true,
    };
}

public static class GameMusic
{
    public static readonly MusicCue MainTheme = new()
    {
        Clip = /* ... */,
        Volume = 0.7f,
        FadeInSeconds = 1.5f,
        FadeOutSeconds = 1.5f,
        Loop = true,
    };
}
```

**Reuse cue instances across calls.** Cooldown, max-voices, and `Stop(SfxCue)` are tracked
by reference identity, so a `static readonly` field or a cached lookup is the expected
pattern. Constructing a new `SfxCue` per call disables cooldown/max-voices for that cue.

### 4. Play sound effects

```csharp
_sfx.Play(GameSfx.Click);                            // 2D playback
_sfx.Play(GameSfx.Explosion, transform.position);    // 3D playback when cue.SpatialBlend > 0

SfxHandle hum = _sfx.Play(GameSfx.Hum, SfxPlayArgs.At(transform.position).WithFadeIn(0.5f).Looped());
_sfx.Move(hum, transform.position);                  // every frame, while the loop follows the object
_sfx.Stop(hum, fadeSeconds: 0.5f);                   // stops that one loop among several of the same cue

_sfx.Stop(GameSfx.EngineHum, fadeSeconds: 1f);       // stops every playback of the cue
_sfx.StopAll();                                      // useful at scene transitions
```

#### Muffling

Mark the cues that a wall or a roof would muffle (`Muffled = true`), then drive the muffle from the game. To smooth
a transition, call `SetMuffle` every frame with changing values:

```csharp
float shelter = Mathf.MoveTowards(_shelter, underRoof ? 1f : 0f, Time.deltaTime / 0.4f);
if (shelter > 0f)
    _sfx.SetMuffle(Mathf.Lerp(22000f, 800f, shelter), Mathf.Lerp(1f, 0.6f, shelter));
else
    _sfx.ClearMuffle();
```

### 5. Play music

```csharp
_music.Play(GameMusic.MainTheme);    // fades in over cue.FadeInSeconds
_music.Play(GameMusic.BossTheme);    // crossfades: old cue fades out, new cue fades in
_music.Stop();                       // fades out over cue.FadeOutSeconds
_music.Stop(fadeOverrideSeconds: 0); // stops immediately, ignoring the cue's fade
_music.Pause();                      // pauses in place
_music.Resume();                     // resumes from the paused position

if (_music.IsPlaying)
{
    MusicCue current = _music.Current;
}

_music.CurrentChanged += () => Debug.Log($"Music: {_music.Current?.Clip.name ?? "(none)"}");

// A playlist of the game: TrackFinished comes only when a track that does not loop played to its end.
_music.TrackFinished += finished => _music.Play(NextTrack(finished), restart: true);
```

`Play` with the cue that is already current does nothing; `restart: true` starts it again, crossfading from the
running copy, so a playlist of one track follows itself.

### Pause menus and `AudioListener.pause`

The package does not own game pause. When the host sets `AudioListener.pause = true`, Unity
freezes every source except those marked `ignoreListenerPause`, and the services copy that flag
from the cue on every `Play`:

| Cue | `IgnoreListenerPause` default | Under `AudioListener.pause` |
|-----|-------------------------------|------------------------------|
| `SfxCue` | `false` | freezes, resumes on unpause |
| `MusicCue` | `true` | keeps playing |

Mark the UI sounds that must stay audible in a pause menu:

```csharp
public static readonly SfxCue UiClick = new()
{
    Clips = new[] { /* ... */ },
    IgnoreListenerPause = true,
};
```

Set `IgnoreListenerPause = false` on a `MusicCue` that must stop with the game, such as a
rhythm-game track. `IMusicService.Pause()` / `Resume()` stay independent of the listener pause.

### 6. Audio settings UI

Volumes are stored linearly in the `[0, 1]` range so a UI slider can be bound directly to
`GetVolume` / `SetVolume`. The perceptual `linear^2` curve is applied internally on the
playback path through `GetEffectiveVolume`.

```csharp
musicSlider.value = _settings.GetVolume(EAudioBus.Music);
musicSlider.onValueChanged.AddListener(v => _settings.SetVolume(EAudioBus.Music, v));

masterMuteToggle.isOn = _settings.IsMuted(EAudioBus.Master);
masterMuteToggle.onValueChanged.AddListener(m => _settings.SetMuted(EAudioBus.Master, m));

resetButton.onClick.AddListener(_settings.ResetToDefaults);

_settings.VolumeChanged += bus => Debug.Log($"{bus} volume changed to {_settings.GetVolume(bus)}");
_settings.MutedChanged += bus => Debug.Log($"{bus} muted: {_settings.IsMuted(bus)}");
```

Changes are saved 0.5 s after the last one, so dragging a slider writes once, and also when the application loses
focus, quits, or the service is disposed. A failed write is logged and never breaks the game; the settings stay in
memory. Nothing is written until the player changes a setting. Deleting the stored data (`DeleteAll` or deleting the
settings type) returns the settings to defaults and raises the change events. SFX and music services subscribe to
settings events internally and update the volume of active sources live without restart.

#### Where settings are kept

The settings live in an `IAudioSettingsStore`: `ILocalDataStorage` by default. A game that keeps its volumes elsewhere,
such as in its device settings, implements the store (`TryLoad`, `Save`, `Cleared`) and passes its type:

```csharp
new AudioVContainerInstaller().WithSettingsStore<DeviceSettingsAudioStore>().Install(builder);
```

### How pooling works

`ISfxService` creates a root `[GDF.Audio] SfxRoot` GameObject (marked `DontDestroyOnLoad`) with a fixed number of
voices, each an `AudioSource` with a disabled `AudioLowPassFilter` (32 by default, `WithSfxVoices`). A one-shot frees
its voice when its clip has played to the end on real time; a voice frozen by `AudioListener.pause` waits. Loops keep
their voice until they are stopped. When every voice sounds, a new sound takes a fading voice first, then the voice
with the largest `Priority` number (the least important), the oldest among equals; when every voice matters more than
the new sound, it does not play and `Play` returns the default handle. Cooldown and `MaxVoices` count by cue
reference. After the pool is created, playing, moving and stopping a sound allocate nothing.

`IMusicService` plays each track on its own `AudioSource` under `[GDF.Audio] MusicRoot`. A source returns to a
small pool when its track has faded out or a non-looping track has finished. `IsPlaying` stays `true` while any track
is audible, including one that is fading out after `Stop`.

### Cues added in the inspector

Unity creates a list element added in the inspector with every field zeroed. On load such a cue gets the defaults:
an `SfxCue` with a pitch range of `(0, 0)` gets volume `1`, pitch `(1, 1)` and priority `128`; a `MusicCue` with
volume `0` gets volume `1`, looping and `IgnoreListenerPause`. To silence music, stop it rather than setting volume
`0` on the cue.

Both root GameObjects are destroyed when the service is disposed by the DI container.

## Upgrading from 4.x

- Requires `com.gdf.local-data-storage` 6.0.0.
- `ISfxService.Play` returns an `SfxHandle`; code that ignored the result compiles as before.
- The pool no longer grows: with more than 32 sounds at once, raise `WithSfxVoices` or give the cues priorities.
- `Play(cue)` plays in 2D; pass a position for a 3D cue.
- `AudioSettingsService` takes an `IAudioSettingsStore`: Zenject and Reflex bindings add the store as shown below.

## Tests

EditMode tests run in any project that lists the package in `testables`. Play Mode tests (music fades, pause,
listener pause) compile only with the `GDF_PACKAGE_TEST_HOST` scripting define, in a dedicated test project: in a game
project the root lifetime scope would start the whole game in Play Mode.

## Assembly Definition Notes

`GDF.Audio` uses `autoReferenced: true`.

In most cases, no explicit `.asmdef` reference is required.

## DI Policy

The package exposes service interfaces; the implementations (`AudioSettingsService`, `SfxService`, `MusicService`)
are `public sealed` so any container can construct them.
Catalog ownership stays in the host project: build cues from whatever storage you prefer
(ConfigRepository, plain ScriptableObjects, Addressables, hardcoded constants) and pass
the resolved cue value to the package services.

### VContainer

Use the VContainer installer when your project uses VContainer. UPM installs are enabled automatically when the
`jp.hadashikick.vcontainer` package is present. Source-based or asset-based installs require the
`AUDIO_VCONTAINER` scripting define and a `VContainer` assembly in the project.

## Using with Zenject / Reflex

The package ships only a VContainer installer. Other containers bind the public types directly, next to the
`ILocalDataStorage` binding from `com.gdf.local-data-storage`.

Zenject (`MonoInstaller` or `Installer`):

```csharp
using GDF.Audio.Internal;

Container.Bind<IAudioSettingsStore>().To<LocalDataAudioSettingsStore>().AsSingle();   // or the game's store
Container.Bind<IAudioSettingsService>().To<AudioSettingsService>().AsSingle();
Container.Bind<ISfxService>().To<SfxService>().AsSingle();
Container.Bind<IMusicService>().To<MusicService>().AsSingle();
```

Reflex (`IInstaller`):

```csharp
using GDF.Audio.Internal;

builder.AddSingleton(typeof(LocalDataAudioSettingsStore), typeof(IAudioSettingsStore));   // or the game's store
builder.AddSingleton(typeof(AudioSettingsService), typeof(IAudioSettingsService));
builder.AddSingleton(typeof(SfxService), typeof(ISfxService));
builder.AddSingleton(typeof(MusicService), typeof(IMusicService));
```

## License

MIT. See `LICENSE.md`.
