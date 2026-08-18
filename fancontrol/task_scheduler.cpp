// --------------------------------------------------------------
//
//  Thinkpad Fan Control 2
//  Task Scheduler Autostart Manager (Zero-UAC Startup)
//
// --------------------------------------------------------------

#include "_prec.h"
#include "task_scheduler.h"

std::string TaskSchedulerHelper::GetExecutablePath() {
    char path[MAX_PATH] = { 0 };
    GetModuleFileNameA(NULL, path, MAX_PATH);
    return std::string(path);
}

bool TaskSchedulerHelper::IsAutostartEnabled() {
    char cmd[] = "schtasks.exe /query /tn \"TPFanControl2\" >nul 2>&1";
    int res = system(cmd);
    return res == 0;
}

bool TaskSchedulerHelper::EnableAutostart() {
    std::string exePath = GetExecutablePath();
    if (exePath.empty()) return false;

    // Create a scheduled task that runs with highest available privileges upon user logon
    std::string cmd = "schtasks.exe /create /tn \"TPFanControl2\" /tr \"\\\"" + exePath + "\\\"\" /sc onlogon /rl highest /f >nul 2>&1";
    int res = system(cmd.c_str());
    return res == 0;
}

bool TaskSchedulerHelper::DisableAutostart() {
    char cmd[] = "schtasks.exe /delete /tn \"TPFanControl2\" /f >nul 2>&1";
    int res = system(cmd);
    return res == 0;
}
