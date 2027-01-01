package dev.aryanastra.moss;

import java.util.UUID;

/** A user-authored draft. Never persisted or shared with optional reporting. */
record Feedback(String kind, String subject, String message, String email, int osMajor) {
    static final String ADDRESS = "aryan.connectit@gmail.com";

    Feedback {
        if (kind == null || !kind.matches("bug|idea|question|praise|other")
                || osMajor < 0 || osMajor > 999) throw new IllegalArgumentException();
        subject = field(subject, 120, false);
        message = field(message, 4000, true);
        email = field(email, 254, false);
        if (subject.isEmpty() || message.isEmpty() || (!email.isEmpty() && !validEmail(email)))
            throw new IllegalArgumentException();
    }

    private static String field(String value, int limit, boolean multiline) {
        if (value == null || value.length() > limit) throw new IllegalArgumentException();
        for (int offset = 0; offset < value.length();) {
            int ch = value.codePointAt(offset);
            offset += Character.charCount(ch);
            if (multiline && (ch == '\t' || ch == '\n' || ch == '\r')) continue;
            if (Character.isISOControl(ch) || Character.getType(ch) == Character.SURROGATE ||
                    (!multiline && (ch == 0x2028 || ch == 0x2029))) throw new IllegalArgumentException();
        }
        return value.replaceAll("^[\\p{Z}\\s\\uFEFF]+|[\\p{Z}\\s\\uFEFF]+$", "");
    }

    private static boolean validEmail(String email) {
        int at = email.indexOf('@');
        if (at < 1 || at > 64) return false;
        String local = email.substring(0, at);
        if (local.startsWith(".") || local.endsWith(".") || local.contains("..")
                || !local.matches("[a-zA-Z0-9!#$%&'*+/=?^_\\x60{|}~.-]+")) return false;
        String[] domain = email.substring(at + 1).split("[.]", -1);
        if (domain.length < 2 || !domain[domain.length - 1].matches(".*[a-zA-Z].*")) return false;
        for (String label : domain)
            if (!label.matches("[a-zA-Z0-9](?:[a-zA-Z0-9-]{0,61}[a-zA-Z0-9])?")) return false;
        return true;
    }

    String title() { return "[Moss Android · " + kind + "] " + subject; }

    String body(String version) {
        return message + (email.isEmpty() ? "" : "\n\nReply to " + email)
                + (osMajor == 0 ? "" : "\n\nMoss " + version + " · Android " + osMajor + " · 2D");
    }

    record Submission(String id, Feedback draft) {}

    Submission submit(Submission previous) {
        return previous != null && equals(previous.draft)
                ? previous : new Submission(UUID.randomUUID().toString(), this);
    }
}
