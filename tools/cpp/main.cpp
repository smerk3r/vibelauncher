#include <cstdlib>
#include <filesystem>
#include <iostream>
#include <string>
#ifdef _WIN32
#include <windows.h>
#endif

int main() {
#ifdef _WIN32
    char buffer[32768]{};
    const DWORD length = GetEnvironmentVariableA("JAVA_HOME", buffer, sizeof(buffer));
    if (length > 0 && length < sizeof(buffer)) {
        const auto java = std::filesystem::path(buffer) / "bin" / "java.exe";
        if (std::filesystem::exists(java)) {
            std::cout << "JAVA_HOME runtime: " << java.string() << '\n';
            return 0;
        }
    }
    const int result = std::system("where java >nul 2>nul");
#else
    const int result = std::system("command -v java >/dev/null 2>&1");
#endif
    if (result == 0) {
        std::cout << "Java executable is available on PATH.\n";
        return 0;
    }
    std::cerr << "Java was not found. Install a supported Java runtime or configure JAVA_HOME.\n";
    return 1;
}
