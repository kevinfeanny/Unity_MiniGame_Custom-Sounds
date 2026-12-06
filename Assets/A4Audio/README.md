# A4Audio – Assignment 4 audio system (FPS Microgame)

```
A4Audio/
  Scripts/
    AudioManager.cs      central system: music crossfades/stingers, dialogue, pooled SFX, snapshots
    SoundDef.cs          ScriptableObject: clips + random pitch/volume + 3D settings
    AudioZone.cs         room trigger: reverb snapshot + music change
    NarrationTrigger.cs  plays your recorded lines
    FootstepAudio.cs     surface-aware footsteps + landing
    SurfaceAudio.cs      marks a floor / water volume for footsteps
    SoundPlayer.cs       generic emitter (weapon shots, 3D ambient loops)
  Editor/
    OldAudioCleaner.cs   finds and removes the Microgame's built-in audio
```

---

## 0. Back up first
Close Unity, copy the whole project folder (or `git init` + commit). Step 2 edits many prefabs.

## 1. Import
Drag the `A4Audio` folder into your project's `Assets/` folder. Wait for it to compile, then check the Console for errors.

> The Microgame already has a class called `AudioManager` (`Unity.FPS.Game.AudioManager`). Ours is `A4Audio.AudioManager`, so they don't clash. **Don't delete the Microgame's AudioManager component**, because its `AudioUtility` code still looks for it. Once its clips are gone it's silent and harmless.

## 2. Remove the old audio
1. Open the main scene.
2. **Tools → A4 Audio → 1. Report old audio.** This lists every AudioClip reference and writes `OldAudioReport.txt` next to your Assets folder. Skim it so you know which sounds existed (weapon shots, footsteps, jump/land, pickups, impacts, enemy alerts). That list is your checklist of sounds to replace.
3. **Tools → A4 Audio → 2. Remove old audio**, then **save the scene** (Ctrl+S).
4. Press Play and walk around, shoot, and jump. If the Console shows errors like `PlayOneShot was called with a null AudioClip`, double-click the error and comment out that line (or wrap it in `if (clip != null)`).
5. Delete the old audio files from the Microgame's Audio folder. The old mixer asset can go too, but only if nothing references it.

## 3. Build the Audio Mixer
**Assets → Create → Audio Mixer**, name it `GameMixer`, then open Window → Audio → Audio Mixer.

**Groups** (click + under Master): `Music`, `SFX`, `Ambience`, `Dialogue`, `Reverb` (optionally `UI`).

**Reverb return bus (Req 3)**
- On **Reverb**: Add Effect → **Receive**, then Add Effect → **SFX Reverb**. Set the SFX Reverb's **Dry Level to -10000** (wet only, since it's a return).
- On **SFX** and **Ambience**: Add Effect → **Send**, Receive = `Reverb\Receive`, Send Level ≈ 0 dB.
- Music and narration get no send and stay dry. Say so in your write-up: non-diegetic music and the narrator are not in the room, so dry is the appropriate reverb setting. If any dialogue is in-world (a radio, an NPC), add a Send on Dialogue too.

**Ducking (Req 6)**
- On **Music**: Add Effect → **Duck Volume**.
- On **Dialogue**: Add Effect → **Send**, Receive = `Music\Duck Volume`, Send Level 0 dB.
- Starting values: Threshold ≈ -35 dB, Ratio ≈ 400–600 %, Attack ≈ 50 ms, Release ≈ 500–800 ms. Tune by ear until the music clearly dips (about 8–12 dB) when you speak and comes back smoothly.

**Snapshots = one per room (Req 3)**
Rename the default snapshot to your first room (e.g. `Corridor`). Add more with the + next to Snapshots (e.g. `SmallRoom`, `Hall`). Select each snapshot, click the Reverb group, and set its SFX Reverb parameters. These are rough starting values; adjust by ear:

| Parameter | SmallRoom | Corridor | Hall |
|---|---|---|---|
| Room (mB) | -1000 | -800 | -400 |
| Decay Time (s) | 0.5 | 1.2 | 3.0 |
| Reflections (mB) | -500 | -800 | -1200 |
| Reverb (mB) | -800 | -600 | -200 |
| Diffusion / Density | 100 / 100 | 100 / 100 | 100 / 100 |

Starting levels: Dialogue 0 dB, SFX -6 dB, Ambience -10 dB, Music -12 dB.

## 4. AudioManager object
Create an empty GameObject called `A4AudioManager` and add **AudioManager**. Assign the mixer, the groups, Starting Snapshot (first room), and Starting Music.

## 5. Sound Defs
**Create → A4 Audio → Sound Def** for each sound. Suggested settings:

| Sound | Clips | Pitch | Spatial | Max | Notes |
|---|---|---|---|---|---|
| Footsteps_Concrete / _Metal / _Water | 4–6 each | 0.92–1.08 | 0.6 | 3 | Req 4 + 7 |
| Land_* | 1–2 | 0.95–1.05 | 0.6 | 1 | |
| Shot_Player | 2–3 | 0.95–1.05 | 0.3 | 4 | |
| Shot_Enemy | 2–3 | **0.85–1.15** | 1 | 4 | Req 4 (obvious randomization) |
| Impact | 3–4 | 0.9–1.1 | 1 | 6 | |
| Hum_Generator | 1 | 1–1 | **1** | 1 | **Loop**, Channel Ambience, min 2 / max 15: the Req 2 3D sound |

## 6. Footsteps (Req 7)
- Select the **Player** (the object with the CharacterController) and add **FootstepAudio** with the default footsteps and landing.
- On a metal floor or catwalk object, add **SurfaceAudio** (Metal defs).
- Water: add a cube (thin, covering a floor area), tick **Is Trigger**, remove its renderer (or use a blue transparent material), and add **SurfaceAudio** (Water defs). Walking in switches the footsteps; the Console logs `Footstep surface -> Water`.

## 7. Rooms (Req 3 + 5)
For each room, create an empty GameObject with a **BoxCollider** covering the room (it auto-sets Is Trigger) and add **AudioZone**. Assign that room's snapshot. Assign Music on at least one zone, and give one transition a **stinger**.
Check that the Player is tagged `Player`. The zone needs that tag to detect it.

## 8. Narration (Req 1 + 6)
Record 3–5 short lines in Audacity (mono WAV, normalized, with tiny fades at the start and end). Add **NarrationTrigger** with an intro line and Play On Start ticked, plus trigger boxes at key spots ("This generator powers the facility…" near the hum).

## 9. Weapon & enemy shots (Req 4)
- Weapon prefabs (player weapons in `Assets/FPS/Prefabs/Weapons`, plus the enemy's weapon): add **SoundPlayer**, set Sound to the shot def, and set Emit Point to the muzzle.
- Open `WeaponController.cs` and find the line where the shoot sound was played (search `ShootSfx`). Add next to it:
  ```csharp
  var a4 = GetComponent<A4Audio.SoundPlayer>();
  if (a4 != null) a4.Play();
  ```
- Do the same for impacts: in `ProjectileStandard.cs`, near `ImpactSfxClip`, call `A4Audio.AudioManager.PlaySfx(yourImpactDef, point)` with a `public A4Audio.SoundDef` field you add.
- If you get *"namespace A4Audio could not be found"* inside Microgame scripts, the Microgame is using assembly definitions. Tell me and I'll give you the asmdef fix.

## 10. Requirement checklist (for your write-up)

| # | Requirement | Where it is |
|---|---|---|
| 1 | Music / SFX / dialogue | AudioManager music, SoundDefs, NarrationTrigger |
| 2 | 3D vs 2D | Generator hum (spatial 1) vs music and narration (2D) |
| 3 | Reverb that changes | Reverb return + per-room snapshots via AudioZone |
| 4 | Randomization | SoundDef random clip, pitch and volume (enemy shots, footsteps) |
| 5 | Music change, smooth | AudioZone → equal-power crossfade / stinger |
| 6 | Ducking | Dialogue Send → Music Duck Volume |
| 7 | State-based SFX | Footsteps change on metal and water (SurfaceAudio) |

**Mixing rubric built in:** every stop fades (no abrupt cut-offs), per-sound voice limits keep gunfire from piling up, music and dialogue have top priority, and footsteps stop the moment you stop.
