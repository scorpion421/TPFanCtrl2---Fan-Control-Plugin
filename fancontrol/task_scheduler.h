// --------------------------------------------------------------
//
//  Thinkpad Fan Control 2
//  Task Scheduler Autostart Manager (Zero-UAC Startup)
//
// --------------------------------------------------------------

#ifndef TASK_SCHEDULER_H
#define TASK_SCHEDULER_H

#pragma once

#include <string>

class TaskSchedulerHelper {
public:
    static bool IsAutostartEnabled();
    static bool EnableAutostart();
    static bool DisableAutostart();
    static std::string GetExecutablePath();
};

#endif // TASK_SCHEDULER_H
