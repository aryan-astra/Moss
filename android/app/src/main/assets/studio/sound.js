// Android's short native cues never ask the media player to yield audio focus.
// Keep the same interface as the bundled pet's browser sound module.
export function createSounds() {
  return {
    play(pet, cue) { window.MossAndroid?.playSound?.(pet, cue); },
    pause() { window.MossAndroid?.pauseSounds?.(); },
  };
}
