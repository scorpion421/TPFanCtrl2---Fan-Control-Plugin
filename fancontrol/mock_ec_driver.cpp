// --------------------------------------------------------------
//
//  Thinkpad Fan Control 2
//  Mock EC Driver (Simulation & Test Fallback)
//
// --------------------------------------------------------------

#include "_prec.h"
#include "mock_ec_driver.h"

MockECDriver::MockECDriver()
    : m_isOpen(false), m_lastCommand(0), m_stateStep(0), m_targetOffset(0), m_activeFanSwitch(0) {
    ResetECState();
}

MockECDriver::~MockECDriver() {
    Close();
}

void MockECDriver::ResetECState() {
    m_ecMemory.fill(0);

    // Default Fan Status: 0x80 (BIOS control)
    m_ecMemory[0x2F] = 0x80;

    // Default Fan Switch: 0
    m_ecMemory[0x31] = 0x00;

    // Default plausible temperatures
    m_ecMemory[0x78] = 48; // CPU
    m_ecMemory[0x79] = 42; // APS
    m_ecMemory[0x7A] = 38; // CRD
    m_ecMemory[0x7B] = 50; // GPU
    m_ecMemory[0x7C] = 32; // BAT
    m_ecMemory[0x7D] = 0x80; // n/a
    m_ecMemory[0x7E] = 31; // BAT
    m_ecMemory[0x7F] = 0x80; // n/a

    m_ecMemory[0xC0] = 45; // BUS
    m_ecMemory[0xC1] = 44; // PCI
    m_ecMemory[0xC2] = 46; // PWR
    m_ecMemory[0xC3] = 0x80; // n/a

    // Default Fan RPM (e.g. 2350 RPM -> 0x092E)
    m_ecMemory[0x84] = 0x2E; // LSB
    m_ecMemory[0x85] = 0x09; // MSB
}

void MockECDriver::SimulateThermalDynamics() {
    unsigned char fanCtrl = m_ecMemory[0x2F];
    int fanLevel = fanCtrl & 0x0F;
    if (fanCtrl & 0x80) fanLevel = 3; // BIOS default

    // Slight temperature fluctuations
    static int cycleCounter = 0;
    cycleCounter++;

    if (fanLevel == 0) {
        // Temperature slowly rises if fan is off
        if (cycleCounter % 3 == 0 && m_ecMemory[0x78] < 85) {
            m_ecMemory[0x78]++;
            m_ecMemory[0x7B]++;
        }
        m_ecMemory[0x84] = 0;
        m_ecMemory[0x85] = 0;
    } else {
        // Temperature stabilizes or drops
        if (cycleCounter % 2 == 0 && m_ecMemory[0x78] > 42) {
            m_ecMemory[0x78]--;
            m_ecMemory[0x7B]--;
        }
        int rpm = 1800 + fanLevel * 380;
        m_ecMemory[0x84] = (unsigned char)(rpm & 0xFF);
        m_ecMemory[0x85] = (unsigned char)((rpm >> 8) & 0xFF);
    }
}

bool MockECDriver::Open() {
    m_isOpen = true;
    ResetECState();
    return true;
}

void MockECDriver::Close() {
    m_isOpen = false;
}

bool MockECDriver::IsOpen() const {
    return m_isOpen;
}

unsigned char MockECDriver::ReadPort(unsigned short port) {
    if (!m_isOpen) return 0;

    // ACPI EC Control Ports (0x1604, 0x66)
    if (port == 0x1604 || port == 0x66) {
        // Return status bits: 0 means ready (IBF=0, OBF=0)
        return 0x00;
    }

    // ACPI EC Data Ports (0x1600, 0x62)
    if (port == 0x1600 || port == 0x62) {
        if (m_lastCommand == 0x80) { // READ command
            SimulateThermalDynamics();
            unsigned char val = m_ecMemory[m_targetOffset & 0xFF];
            m_lastCommand = 0;
            return val;
        }
    }

    return 0;
}

void MockECDriver::WritePort(unsigned short port, unsigned char value) {
    if (!m_isOpen) return;

    // ACPI EC Control Ports (0x1604, 0x66)
    if (port == 0x1604 || port == 0x66) {
        m_lastCommand = value;
        m_stateStep = 1;
        return;
    }

    // ACPI EC Data Ports (0x1600, 0x62)
    if (port == 0x1600 || port == 0x62) {
        if (m_stateStep == 1) {
            // Offset specified
            m_targetOffset = value;
            if (m_lastCommand == 0x81) { // WRITE command
                m_stateStep = 2;
            } else {
                m_stateStep = 0;
            }
        } else if (m_stateStep == 2) {
            // Data byte to write
            m_ecMemory[m_targetOffset & 0xFF] = value;
            if (m_targetOffset == 0x31) {
                m_activeFanSwitch = value;
            }
            m_stateStep = 0;
            m_lastCommand = 0;
        }
    }
}

void MockECDriver::SetSimulatedSensorTemp(int sensorIdx, unsigned char tempC) {
    if (sensorIdx >= 0 && sensorIdx < 8) {
        m_ecMemory[0x78 + sensorIdx] = tempC;
    } else if (sensorIdx >= 8 && sensorIdx < 12) {
        m_ecMemory[0xC0 + (sensorIdx - 8)] = tempC;
    }
}
