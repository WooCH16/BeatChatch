# BeatCatch demo audio

All nine WAVs are original synthesized audio created specifically for this project on 2026-10-27. No third-party samples, recordings, voice, music loops, or copied compositions were used. They may be used, modified, and distributed with this project without external attribution requirements. This statement documents source provenance; it does not promise legal copyright exclusivity for generated material.

`BeatGarden_128BPM.wav`: original instrumental arrangement, 128 BPM, 148 beats, 69.375 seconds, 48 kHz mono signed 16-bit PCM. The first four beats count in. Revision 2026-11-02: a 4-beat (1.875 s) rest with 10 ms fades was inserted before each monster Call at original beats 4, 24, 44, 64, 84 and 104, so each Call starts 16 beats before its response phrase (the original 124-beat track had 0 beats of lead, which put the first demonstration note on the hit line). The percussion, bass, sparse arpeggio and pads form a quiet music bed. Call and final X cues are separate files dynamically scheduled against the same DSP clock, allowing existing segment restart behavior.

`Call.wav`: each monster demonstration note. `FinalReady.wav`: one beat before the final X. `CaptureSignal.wav`: final X time. `Input.wav`: player rhythm key / on-screen input feedback. `UI.wav`: button and selection feedback. `Success.wav`, `Failure.wav`: capture resolution. `Miss.wav`: missed normal rhythm note.

Relative gains: BGM 0.65, DSP signals 0.65, result 0.50, input 0.25, UI click 0.30 / navigation 0.25, miss 0.225. All use the existing persisted master `AudioListener.volume`; no separate mixer or package is required. DSP voices are stopped on clock pause and rebuilt from the restored segment start on resume. These levels require listening on the target speakers/headphones before final acceptance.

Regeneration source: workspace `work/week6-audio-generate.py` (Python with NumPy); metrics: `work/week6-audio-metrics.json`. Existing timing-test audio is retained unchanged. Apply in Unity using **BeatCatch → Demo → Apply Audio** or `BeatCatch.EditorTools.DemoAudioBuilder.Apply()`; this edits only the GameplayValidation bootstrap through Editor APIs.
