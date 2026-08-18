// --------------------------------------------------------------
//
//  Thinkpad Fan Control 2
//  TVicPort Driver Implementation
//
// --------------------------------------------------------------

#include "_prec.h"
#include "tvicport_driver.h"
#include "TVicPort.h"

TVicPortDriver::TVicPortDriver()
    : m_isOpen(false), m_status(ECDriverStatus::NotInitialized) {
}

TVicPortDriver::~TVicPortDriver() {
    Close();
}

bool TVicPortDriver::Open() {
    if (m_isOpen) {
        return true;
    }

    // Attempt to open TVicPort driver
    __try {
        if (!OpenTVicPort()) {
            m_status = ECDriverStatus::DriverNotFound;
            m_isOpen = false;
            return false;
        }

        if (!IsDriverOpened()) {
            m_status = ECDriverStatus::DriverNotFound;
            m_isOpen = false;
            return false;
        }

        // Enable hardware access
        SetHardAccess(TRUE);
        if (!TestHardAccess()) {
            m_status = ECDriverStatus::AccessDenied;
            CloseTVicPort();
            m_isOpen = false;
            return false;
        }

        m_isOpen = true;
        m_status = ECDriverStatus::Success;
        return true;
    }
    __except (EXCEPTION_EXECUTE_HANDLER) {
        m_status = ECDriverStatus::BlockedByHVCI;
        m_isOpen = false;
        return false;
    }
}

void TVicPortDriver::Close() {
    if (m_isOpen) {
        __try {
            SetHardAccess(FALSE);
            CloseTVicPort();
        }
        __except (EXCEPTION_EXECUTE_HANDLER) {
        }
        m_isOpen = false;
    }
}

bool TVicPortDriver::IsOpen() const {
    return m_isOpen;
}

unsigned char TVicPortDriver::ReadPort(unsigned short port) {
    if (!m_isOpen) return 0;
    __try {
        return ::ReadPort(port);
    }
    __except (EXCEPTION_EXECUTE_HANDLER) {
        return 0;
    }
}

void TVicPortDriver::WritePort(unsigned short port, unsigned char value) {
    if (!m_isOpen) return;
    __try {
        ::WritePort(port, value);
    }
    __except (EXCEPTION_EXECUTE_HANDLER) {
    }
}

const char* TVicPortDriver::GetStatusDescription() const {
    switch (m_status) {
    case ECDriverStatus::Success:
        return "TVicPort driver loaded successfully.";
    case ECDriverStatus::DriverNotFound:
        return "TVicPort driver not found or not installed.";
    case ECDriverStatus::AccessDenied:
        return "Access denied to TVicPort driver (Administrator rights required).";
    case ECDriverStatus::BlockedByHVCI:
        return "TVicPort driver blocked by Windows Memory Integrity / HVCI.";
    default:
        return "TVicPort driver not initialized.";
    }
}
