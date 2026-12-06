# VibeLauncher supporting tools

The Windows desktop application is written in C# / WPF. Supporting utilities are kept separate so the launcher does not need several language runtimes just to open.

- `java/`: Java 17+ runtime inspector, built with Maven.
- `python/`: Python 3 profile JSON validator.
- `cpp/`: C++17 Java-runtime discovery probe, built with CMake.

These are developer/support utilities, not alternate implementations of the launcher UI. The C# application remains the entry point and starts the actual Minecraft Java process.

## Build supporting tools

Java (from `tools/java`): `mvn package`, then run the generated JAR with Java 17+.

Python: `python tools/python/validate_profiles.py path/to/profile.json`.

C++: `cmake -S tools/cpp -B build/cpp && cmake --build build/cpp --config Release`.
