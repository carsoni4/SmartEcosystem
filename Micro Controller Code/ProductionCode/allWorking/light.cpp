#include "Arduino_LED_Matrix.h"
#include "config.h"

//light presets
const uint32_t allOn[] = {
  0xFFFFFFFF,
  0xFFFFFFFF,
  0xFFFFFFFF
};

const uint32_t allOff[] = {
  0x00000000,
  0x00000000, 
  0x00000000
};

//Lighting Matrix On Board
ArduinoLEDMatrix matrix;

void initLights() {
  matrix.begin();
}

//Will be used when it is not possible to send a notification to the user for an error
void generalError(NotificationType type) {
  int delayTime = 1000;
  
  if(type == NotificationType::SDCARD)
    delayTime = 1000;
  if(type == NotificationType::SETUP)
    delayTime = 50;
  if(type == NotificationType::RTC)
    delayTime = 5000;
  
  matrix.loadFrame(allOn);
  delay(delayTime);
  matrix.loadFrame(allOff);
  delay(delayTime);
}