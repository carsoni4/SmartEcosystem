#ifndef CONFIG_H
#define CONFIG_H
#include <Arduino.h>

//Sensor Pins
#define TEMP_PIN 7
#define PH_PIN A2
#define DO_PIN A0
#define TURB_PIN A1
#define SERVO_PIN 9

// SPI chip select pins
#define CAMERA_CS 2
#define SD_CS 4

// Hardware debug mode
// Leave true while debugging.
// Change to false when you want the normal program to run again.
#define DEBUG_HARDWARE false

//Voltages
#define CAL1_V 708.70
#define CAL1_T 20.56

//Camera
#define CHUNK_SIZE 512

#define databaseFileName "db.csv"

//Wifi
extern const char* ssid;
extern const char* password;
#define apSSID "FishtankAccessPoint"
#define apPassword "12345678"

//Server
#define server "fishtankisu.duckdns.org"
extern uint16_t port;
extern const char* root_ca;

enum InitReturnType { //Defines how I will act on DB for init check
    NOFILE,
    INITTRUE,
    INITFALSE,
    INITMISSING,
    INITINVALID
};

//Notifications
enum NotificationType {
    FILTER,
    PH,
    TURB,
    OXYGEN,
    TEMP,
    SDCARD,
    SETUP,
    RTC
};

struct sensorReading {
    NotificationType type;
    bool alert;
    float value;
};

//Normal Reading Values / Plus Minus Normal Range
extern const float PH_NORMAL;
extern const float PH_PM;

extern const float TURB_NORMAL;
extern const float TURB_PM;

extern const float OXYGEN_NORMAL;
extern const float OXYGEN_PM;

extern const float TEMP_NORMAL;
extern const float TEMP_PM;

#endif