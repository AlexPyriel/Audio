# Changelog

## [5.1.1] - 2026-12-16

Patch release: the SFX and music services allocate nothing per frame.

### Fixed

- `SfxService` and `MusicService` waited for each frame through `UniTask.Yield(...).SuppressCancellationThrow()`,
  which wraps every pending wait in a new object: 24 B of garbage per service on every frame of the game (48–72 B per
  frame measured on an Android player). The loops now await a plain `UniTask.Yield`, whose promise comes from UniTask's
  pool, and end on the cancellation of `Dispose`.

## [5.1.0] - 2026-12-16

Minor release: a cue sets the fall-off, the Doppler level and the loop start of the voice that plays it. Cues that
do not set them sound as before.

### Added

- `SfxCue.Rolloff` (`ESfxRolloff`: `Logarithmic`, `Linear`), `MinDistance`, `MaxDistance` and `DopplerLevel`, applied
  to the voice on every play; the defaults are Unity's `AudioSource` values (logarithmic, 1 m, 500 m, Doppler 1), also
  for a cue added in the inspector and a cue saved by 5.0. A maximum distance below the minimum plays as the minimum.
- `SfxCue.RandomLoopStart`: a looping play starts at a random point of its clip.

## [5.0.0] - 2026-12-03

Breaking release: sound effects return handles and play on a fixed pool of voices with stealing by priority, a muffle
filters marked sounds, music reports a finished track and restarts on request, and the settings store can be replaced.

### Added

- `SfxHandle` from every `ISfxService.Play`: `Stop(handle, fadeSeconds)`, `Move(handle, position)`, `IsPlaying(handle)`.
- `SfxPlayArgs` (`At`, `WithGain`, `WithFadeIn`, `Looped`) and `Play(cue, args)`.
- `SfxCue.Muffled`, `ISfxService.SetMuffle(cutoffHz, volume)` and `ClearMuffle()`: a low-pass filter and a volume drop
  on every marked sound, playing or started later.
- `IMusicService.TrackFinished` and `Play(cue, restart: true)`.
- `IAudioSettingsStore` with `LocalDataAudioSettingsStore`; `AudioVContainerInstaller.WithSettingsStore<TStore>()`.
- `SfxServiceConfig` and `AudioVContainerInstaller.WithSfxVoices(n)`.

### Changed (breaking)

- `ISfxService.Play` returns `SfxHandle`; `Stop(SfxCue)` takes an optional fade.
- The SFX pool has a fixed number of voices (32 by default) instead of 16 that grow without limit. A full pool gives a
  fading voice, then the least important, oldest one to a new sound; a sound less important than every voice does
  not play.
- `Play(cue)` plays in 2D even for a cue with a spatial blend, as the contract always said.
- Playing, moving and stopping a sound allocate nothing; one-shots end by their length on real time, not by polling
  `AudioSource.isPlaying`.
- `AudioSettingsService` takes an `IAudioSettingsStore` instead of `ILocalDataStorage`.
- Requires `com.gdf.local-data-storage` 6.0.0.

## [4.0.1] - 2026-11-30

Patch release: the 4.0.0 changelog section opens with its summary. No code changes.

### Changed

- The 4.0.0 section of this changelog starts with a one-line summary of that release.
- README install examples point to the patch tags.

## [4.0.0] - 2026-11-30

Breaking release: the namespace becomes `GDF.Audio`, the package requires `com.gdf.local-data-storage` 5.0.0, and stored
audio settings start from the defaults.

### Changed (breaking)

- Namespaces carry the `GDF.` prefix: `Audio` → `GDF.Audio` (with `.Internal` and `.Installers.VContainer`). Replace
  `using Audio;` with `using GDF.Audio;`. Assembly names do not change.
- Requires `com.gdf.local-data-storage` 5.0.0.
- Audio settings saved by earlier versions are not read: the save key follows the type's full name. Players start with
  the default volumes.

## [3.0.0] - 2026-11-29

Depends on `com.gdf.local-data-storage` 4.0.0, which does not read saves written by 3.x: stored audio settings
start from defaults after the upgrade.

### Changed

- Depends on `com.gdf.local-data-storage >= 4.0.0`.
- `MusicService` plays each track on its own pooled source and advances fades on real time.
- `AudioSettingsService` saves 0.5 s after the last change and on focus loss, quit and `Dispose`; it writes nothing
  until a setting changes. It is `IDisposable`.
- `IMusicService.Play` resumes paused music.

### Fixed

- `Stop` during a fade-in stops the music.
- Bus volume changes apply to tracks that are fading in or out.
- A new track no longer cuts a track that is still fading out.
- A non-looping track that has finished plays again on the next `Play`.
- `Pause` holds a crossfade; `Resume` continues it.
- `IsPlaying` stays `true` while a track fades out.
- No calls on destroyed sources after the music root is destroyed.
- A failed settings write no longer throws from the constructor or setters.
- Deleting the stored settings returns them to defaults.
- Cues added in the inspector play at full volume instead of silently.
- The services start under Medium and High managed code stripping: their constructors are marked `[Preserve]`,
  so VContainer can still create them after the Unity linker runs.

## [2.1.0] - 2026-11-17

### Added

- `SfxCue.IgnoreListenerPause` (default `false`) and `MusicCue.IgnoreListenerPause` (default `true`).
  Under `AudioListener.pause`, gameplay SFX freeze while music and flagged UI SFX keep playing.

### Fixed

- `SfxService` no longer recycles a pooled source that is frozen by `AudioListener.pause`, so a sound
  played during a pause cannot cut a gameplay sound that should resume afterward.

## [2.0.0] - 2026-11-06

Breaking release for projects on Zenject or Reflex. VContainer projects upgrade with no code changes.

### Changed

- `AudioSettingsService`, `SfxService` and `MusicService` are `public sealed`, so any DI container can bind them.
- Depends on `com.gdf.local-data-storage >= 3.0.0`.

### Removed

- Zenject installer (`AudioZenjectInstaller`) and Reflex installer (`AudioReflexInstaller`). The README section
  "Using with Zenject / Reflex" shows the replacement bindings.

## [1.1.0] - 2026-11-01

### Changed

- **Depends on `com.gdf.local-data-storage >= 2.0.0`.** The runtime API that the package uses
  (`Save<T>` / `TryLoad<T>`) is unchanged by the dependency bump; no code changes are required for
  consumers. Downstream projects that keep the default installer configuration (PlayerPrefs backend
  + AES encryption + legacy pass phrase) read existing v1 saves without migration.

### Internal

- Test fake `InMemoryLocalDataStorage` extended to the full v2 interface (slot overloads, async
  variants, events). No public API or behavior change for the Audio package itself.

## [1.0.0] - 2026-05-27

- Initial public release of the package.
- Cue-driven playback API exposed through `ISfxService` and `IMusicService`.
- Per-bus audio settings (master, music, SFX) persisted via `com.gdf.local-data-storage`, exposed through `IAudioSettingsService`.
- `SfxCue` supports clip variations, pitch randomization, mixer group routing, cooldown, max-voices, priority, spatial blend, and looping.
- `MusicCue` supports per-cue mixer group, symmetric fade-in/out, and loop control.
- Two-source music crossfade orchestrated with `UniTask`.
- World-positional SFX via `Play(cue, Vector3)` overload.
- Looped SFX with explicit `Stop(cue)` and `StopAll()` control.
- Optional `AudioMixer` integration: cues without a mixer group play through `AudioSource.volume` directly.
- Perceptual `linear²` volume curve applied through `GetEffectiveVolume`.
- DI installers for VContainer, Zenject/Extenject, and Reflex.
