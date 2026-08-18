// --------------------------------------------------------------
//
//  Thinkpad Fan Control 2
//  System Info & ThinkPad Model Detection
//
// --------------------------------------------------------------

#include "_prec.h"
#include "sys_info.h"
#include <vector>

bool SysInfo::IsRunningAsAdmin() {
    BOOL isAdmin = FALSE;
    PSID adminGroup = NULL;
    SID_IDENTIFIER_AUTHORITY ntAuthority = SECURITY_NT_AUTHORITY;

    if (AllocateAndInitializeSid(&ntAuthority, 2, SECURITY_BUILTIN_DOMAIN_RID,
        DOMAIN_ALIAS_RID_ADMINS, 0, 0, 0, 0, 0, 0, &adminGroup)) {
        CheckTokenMembership(NULL, adminGroup, &isAdmin);
        FreeSid(adminGroup);
    }
    return isAdmin == TRUE;
}

bool SysInfo::IsMemoryIntegrityHVCIActive() {
    // Check registry for HVCI/HypervisorEnforcedCodeIntegrity
    HKEY hKey;
    if (RegOpenKeyExA(HKEY_LOCAL_MACHINE, "SYSTEM\\CurrentControlSet\\Control\\DeviceGuard\\Scenarios\\HypervisorEnforcedCodeIntegrity", 0, KEY_READ, &hKey) == ERROR_SUCCESS) {
        DWORD enabled = 0;
        DWORD size = sizeof(enabled);
        if (RegQueryValueExA(hKey, "Enabled", NULL, NULL, (LPBYTE)&enabled, &size) == ERROR_SUCCESS) {
            RegCloseKey(hKey);
            return enabled != 0;
        }
        RegCloseKey(hKey);
    }
    return false;
}

std::string SysInfo::GetThinkPadModel() {
    // Read SystemProductName from Registry (Hardware Description / BIOS)
    HKEY hKey;
    char buffer[256] = { 0 };
    DWORD size = sizeof(buffer);

    if (RegOpenKeyExA(HKEY_LOCAL_MACHINE, "HARDWARE\\DESCRIPTION\\System\\BIOS", 0, KEY_READ, &hKey) == ERROR_SUCCESS) {
        if (RegQueryValueExA(hKey, "SystemProductName", NULL, NULL, (LPBYTE)buffer, &size) == ERROR_SUCCESS) {
            RegCloseKey(hKey);
            if (strlen(buffer) > 0) return std::string(buffer);
        }
        RegCloseKey(hKey);
    }

    if (RegOpenKeyExA(HKEY_LOCAL_MACHINE, "HARDWARE\\DESCRIPTION\\System\\BIOS", 0, KEY_READ, &hKey) == ERROR_SUCCESS) {
        size = sizeof(buffer);
        if (RegQueryValueExA(hKey, "SystemFamily", NULL, NULL, (LPBYTE)buffer, &size) == ERROR_SUCCESS) {
            RegCloseKey(hKey);
            if (strlen(buffer) > 0) return std::string(buffer);
        }
        RegCloseKey(hKey);
    }

    return "ThinkPad (Generic / Unknown Model)";
}

std::string SysInfo::GetBIOSVersion() {
    HKEY hKey;
    char buffer[256] = { 0 };
    DWORD size = sizeof(buffer);

    if (RegOpenKeyExA(HKEY_LOCAL_MACHINE, "HARDWARE\\DESCRIPTION\\System\\BIOS", 0, KEY_READ, &hKey) == ERROR_SUCCESS) {
        if (RegQueryValueExA(hKey, "BIOSVersion", NULL, NULL, (LPBYTE)buffer, &size) == ERROR_SUCCESS) {
            RegCloseKey(hKey);
            return std::string(buffer);
        }
        RegCloseKey(hKey);
    }
    return "Unknown BIOS";
}

std::string SysInfo::GetWindowsVersionDescription() {
    // Read CurrentBuildNumber and ProductName from Windows NT CurrentVersion
    HKEY hKey;
    char prodName[128] = { 0 };
    char buildNum[32] = { 0 };
    DWORD size = sizeof(prodName);

    if (RegOpenKeyExA(HKEY_LOCAL_MACHINE, "SOFTWARE\\Microsoft\\Windows NT\\CurrentVersion", 0, KEY_READ, &hKey) == ERROR_SUCCESS) {
        RegQueryValueExA(hKey, "ProductName", NULL, NULL, (LPBYTE)prodName, &size);
        size = sizeof(buildNum);
        RegQueryValueExA(hKey, "CurrentBuildNumber", NULL, NULL, (LPBYTE)buildNum, &size);
        RegCloseKey(hKey);
    }

    std::string desc = strlen(prodName) > 0 ? prodName : "Windows";
    if (strlen(buildNum) > 0) {
        desc += " (Build " + std::string(buildNum) + ")";
    }
    return desc;
}
