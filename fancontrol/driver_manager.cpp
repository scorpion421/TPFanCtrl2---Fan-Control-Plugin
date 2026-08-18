// --------------------------------------------------------------
//
//  Thinkpad Fan Control 2
//  Driver Manager
//
// --------------------------------------------------------------

#include "_prec.h"
#include "driver_manager.h"

std::unique_ptr<IECDriver> DriverManager::s_activeDriver = nullptr;
bool DriverManager::s_mockAllowed = true;

bool DriverManager::Initialize(bool allowMockFallback) {
    s_mockAllowed = allowMockFallback;

    // First attempt: TVicPort hardware driver
    auto tvicDriver = std::make_unique<TVicPortDriver>();
    if (tvicDriver->Open()) {
        s_activeDriver = std::move(tvicDriver);
        return true;
    }

    // Fallback: If allowed, use Mock EC simulation driver so the app can start and display diagnostics
    if (allowMockFallback) {
        auto mockDriver = std::make_unique<MockECDriver>();
        if (mockDriver->Open()) {
            s_activeDriver = std::move(mockDriver);
            return true;
        }
    }

    return false;
}

void DriverManager::Shutdown() {
    if (s_activeDriver) {
        s_activeDriver->Close();
        s_activeDriver.reset();
    }
}

IECDriver* DriverManager::GetActiveDriver() {
    return s_activeDriver.get();
}

bool DriverManager::IsDriverActive() {
    return s_activeDriver != nullptr && s_activeDriver->IsOpen();
}

ECDriverType DriverManager::GetActiveDriverType() {
    if (!s_activeDriver) return ECDriverType::None;
    return s_activeDriver->GetType();
}

const char* DriverManager::GetActiveDriverName() {
    if (!s_activeDriver) return "No driver loaded";
    return s_activeDriver->GetName();
}

const char* DriverManager::GetActiveDriverStatus() {
    if (!s_activeDriver) return "Driver not initialized.";
    return s_activeDriver->GetStatusDescription();
}
