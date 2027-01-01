package dev.aryanastra.moss;

/** Local clip names and voice pitches from the bundled pet's sound profiles.
 * The WebView supplies an action, never an asset path. */
final class PetVoice {
    private PetVoice() {}

    static String clip(String pet, String cue, int stroke) {
        if (pet == null || cue == null) return null;
        String voice = switch (pet) {
            case "midnight", "soot", "tiger", "lion" -> "mrow";
            case "snorlax", "persian", "sphynx", "bengal", "ragdoll", "munchkin",
                    "shorthair", "bobtail", "fold" -> "mew";
            case "pip", "spitz", "collie", "terrier", "pug", "dachshund", "retriever", "rocky" -> "dog";
            case "wolf", "ember", "otter" -> "fox";
            case "bramble", "tamar" -> "hedgehog";
            case "clover", "possum" -> "rabbit";
            case "pipkin", "hamster", "nib" -> "mouse";
            case "boba" -> "panda";
            case "maple", "merlin" -> "bear";
            case "moss", "bao", "clippy", "dot", "f1" -> "bean";
            case "lark", "vesper" -> "bird";
            case "ayush", "quire" -> "finch";
            case "puck" -> "penguin";
            case "ducky", "waffle" -> "duck";
            case "skipper" -> "aviator";
            case "inky", "axolotl" -> "octopus";
            case "capybara", "frog" -> pet;
            case "hermit" -> "shell";
            default -> null;
        };
        if (voice == null) return null;
        boolean cat = voice.equals("mrow") || voice.equals("mew");
        return switch (cue) {
            case "pat" -> !cat ? "pat-" + voice : switch (stroke % 3) {
                case 0 -> "cat-pat";
                case 1 -> "cat-purr";
                default -> "cat-pat-2";
            };
            case "speak" -> voice;
            case "wave" -> cat ? "cat-trill" : voice;
            case "dizzy" -> cat ? "cat-dizzy" : cue;
            case "left", "right", "both" -> "paw-" + cue;
            case "bat", "throw" -> "yarn-" + cue;
            case "shake" -> "soft-tap";
            case "jump", "roll", "dance" -> cue;
            default -> null;
        };
    }

    static float pitch(String pet) {
        return switch (pet) {
            case "soot", "ducky", "dachshund" -> 1.06f;
            case "tiger", "retriever", "possum" -> .86f;
            case "lion", "wolf" -> .79f;
            case "persian" -> .92f;
            case "sphynx" -> 1.08f;
            case "bengal" -> 1.04f;
            case "ragdoll" -> .89f;
            case "munchkin", "terrier" -> 1.14f;
            case "shorthair" -> .97f;
            case "bobtail" -> 1.02f;
            case "fold" -> .95f;
            case "spitz" -> 1.10f;
            case "collie" -> .94f;
            case "pug" -> .91f;
            case "hamster" -> .87f;
            case "axolotl" -> 1.16f;
            case "quire", "tamar" -> .93f;
            case "vesper" -> .71f;
            case "nib" -> 1.18f;
            case "otter" -> 1.22f;
            case "bao" -> .88f;
            case "clippy" -> 1.18f;
            case "dot" -> 1.22f;
            case "merlin" -> .81f;
            case "rocky" -> 1.13f;
            case "f1" -> 1.07f;
            default -> 1f;
        };
    }
}
