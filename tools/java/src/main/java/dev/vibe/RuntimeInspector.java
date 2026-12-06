package dev.vibe;

import java.util.Locale;

/** Prints structured information about the Java runtime running this helper. */
public final class RuntimeInspector {
    private RuntimeInspector() {}

    public static void main(String[] args) {
        Runtime.Version version = Runtime.version();
        System.out.println("java.version=" + System.getProperty("java.version"));
        System.out.println("java.vendor=" + System.getProperty("java.vendor"));
        System.out.println("java.home=" + System.getProperty("java.home"));
        System.out.println("java.arch=" + System.getProperty("os.arch"));
        System.out.println("java.major=" + version.feature());
        if (version.feature() < 17) {
            System.err.println("VibeLauncher tooling requires Java 17 or newer.");
            System.exit(2);
        }
        if (args.length > 0 && args[0].toLowerCase(Locale.ROOT).contains("minecraft")) {
            System.out.println("target=minecraft-java-runtime");
        }
    }
}
