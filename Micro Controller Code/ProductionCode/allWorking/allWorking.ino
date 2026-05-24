#include "network.h"
#include "config.h"
#include "sensors.h"
#include "camera.h"
#include "firstStart.h"
#include "database.h"
#include "Arduino_LED_Matrix.h"
#include "light.h"
#include "feed.h"

#include <RTClib.h>
#include <Wire.h>
#include <SPI.h>
#include <SD.h>

//Time To Send Readings
unsigned long lastSensorTime = 0;
const unsigned long sensorInterval = 60000; //One Minute

unsigned long lastCameraTime = 0;
const unsigned long cameraInterval = 60000; //Thirty Seconds

//TODO:FEED
bool rtcOK = true;

//TODO:FEED
RTC_DS3231 rtc;

void debugI2CBus()
{
  Serial.println();
  Serial.println("===== I2C DEBUG =====");

  Wire.begin();

  int found = 0;

  for (byte address = 1; address < 127; address++)
  {
    Wire.beginTransmission(address);
    byte error = Wire.endTransmission();

    if (error == 0)
    {
      Serial.print("I2C device found at 0x");
      if (address < 16) Serial.print("0");
      Serial.println(address, HEX);
      found++;
    }
  }

  if (found == 0)
  {
    Serial.println("No I2C devices found");
  }

  Serial.println("=====================");
}

bool debugSDCard()
{
  Serial.println();
  Serial.println("===== SD DEBUG =====");

  SPI.begin();

  pinMode(CAMERA_CS, OUTPUT);
  pinMode(SD_CS, OUTPUT);

  digitalWrite(CAMERA_CS, HIGH);
  digitalWrite(SD_CS, HIGH);
  delay(100);

  Serial.print("SD CS pin: ");
  Serial.println(SD_CS);

  Serial.print("Camera CS pin: ");
  Serial.println(CAMERA_CS);

  Serial.println("Starting SD.begin...");

  if (!SD.begin(SD_CS))
  {
    Serial.println("SD FAIL: SD.begin failed");
    Serial.println("Possible causes:");
    Serial.println("- Wrong SD CS pin");
    Serial.println("- Bad SD wiring");
    Serial.println("- SD card not formatted FAT32");
    Serial.println("- SD module voltage issue");
    Serial.println("- Camera module holding MISO");
    Serial.println("===================");
    return false;
  }

  Serial.println("SD.begin PASS");

  File testFile = SD.open("debug.txt", FILE_WRITE);

  if (!testFile)
  {
    Serial.println("SD FAIL: Could not open debug.txt for writing");
    Serial.println("===================");
    return false;
  }

  testFile.println("SD debug write test");
  testFile.close();

  Serial.println("SD write PASS");

  testFile = SD.open("debug.txt");

  if (!testFile)
  {
    Serial.println("SD FAIL: Could not reopen debug.txt");
    Serial.println("===================");
    return false;
  }

  Serial.println("SD read contents:");
  while (testFile.available())
  {
    Serial.write(testFile.read());
  }

  testFile.close();

  Serial.println();
  Serial.println("SD read PASS");
  Serial.println("===================");

  return true;
}

void debugHardware()
{
  Serial.println();
  Serial.println("==============================");
  Serial.println("STARTING HARDWARE DEBUG");
  Serial.println("==============================");

  SPI.begin();
  Wire.begin();

  pinMode(CAMERA_CS, OUTPUT);
  pinMode(SD_CS, OUTPUT);

  digitalWrite(CAMERA_CS, HIGH);
  digitalWrite(SD_CS, HIGH);

  Serial.print("CAMERA_CS = ");
  Serial.println(CAMERA_CS);

  Serial.print("SD_CS = ");
  Serial.println(SD_CS);

  debugI2CBus();

  Serial.println();
  Serial.println("TEST 1: SD by itself");
  bool sd1 = debugSDCard();

  Serial.println();
  Serial.println("TEST 2: Camera after SD");
  bool cam1 = debugCameraSPI();

  Serial.println();
  Serial.println("TEST 3: SD again after camera");
  bool sd2 = debugSDCard();

  Serial.println();
  Serial.println("===== FINAL DEBUG RESULT =====");

  Serial.print("SD first test: ");
  Serial.println(sd1 ? "PASS" : "FAIL");

  Serial.print("Camera test: ");
  Serial.println(cam1 ? "PASS" : "FAIL");

  Serial.print("SD after camera test: ");
  Serial.println(sd2 ? "PASS" : "FAIL");

  if (sd1 && !cam1)
  {
    Serial.println("Likely issue: camera SPI/wiring/CS, or SD module is holding MISO.");
    Serial.println("Try unplugging SD module and run camera test again.");
  }

  if (!sd1 && cam1)
  {
    Serial.println("Likely issue: SD wiring, SD CS, SD card format, or SD module.");
    Serial.println("Try unplugging camera and run SD test again.");
  }

  if (sd1 && cam1 && !sd2)
  {
    Serial.println("Likely issue: camera not releasing SPI bus after use.");
  }

  if (!sd1 && !cam1)
  {
    Serial.println("Likely issue: shared SPI wiring problem, power problem, or wrong SPI pins.");
  }

  if (sd1 && cam1 && sd2)
  {
    Serial.println("SPI devices look okay. Problem is probably later in WiFi upload or image streaming.");
  }

  Serial.println("==============================");
}

void setup()
{
  Serial.begin(9600);
  delay(2000);
  Serial.println("Alive");

  SPI.begin();
  Wire.begin();

  pinMode(CAMERA_CS, OUTPUT);
  digitalWrite(CAMERA_CS, HIGH);

  pinMode(SD_CS, OUTPUT);
  digitalWrite(SD_CS, HIGH);

  if (DEBUG_HARDWARE)
  {
    debugHardware();

    Serial.println();
    Serial.println("DEBUG_HARDWARE is true, so normal setup is stopped here.");
    Serial.println("After debugging, set DEBUG_HARDWARE to false in config.h.");

    while (1)
    {
      delay(1000);
    }
  }

  //Setup Light Matrix
  initLights();

  InitReturnType type = checkDatabase();

  Serial.println("AFTER CHECK");

  if(type == InitReturnType::NOFILE ||
      type == InitReturnType::INITMISSING ||
      type == InitReturnType::INITINVALID) {
      //Fresh Device, No DB File
      initDatabase();
      Serial.println("AFTER INIT DB");
      type = InitReturnType::INITFALSE;
  }

  if(type == InitReturnType::INITFALSE) {
      Serial.println("APSTART");
      Serial.flush();

      //Blocking, wont continue until it is valid
      startAP();

  } else if(type == InitReturnType::INITTRUE){
    //Start AP Also will call this just after it is done. Dont want it to be called twice
    connectToWifi(false);

  } else {
    while(1) {
      generalError(NotificationType::SDCARD); //Should never get here but if it does
    }
  }

  //Connect to wifi allows us to send notifications.
  initSensors();
  initCamera();
  
  //TODO:FEED
  initFeeder();

  //TODO:FEED
  if(!rtc.begin() || rtc.lostPower()) {
    sensorReading rtcNotif;
    rtcNotif.alert = true;
    rtcNotif.value = 0.0;
    rtcNotif.type  = NotificationType::RTC;
    sendNotification(rtcNotif);
    rtcOK = false;
    Serial.println("RTC FAILING");
  }
}

void loop()
{
  unsigned long now = millis();
  DateTime realTimeNow = rtc.now();

   if(now - lastSensorTime >= sensorInterval)
   {
    Serial.println("SENSORSEND SHOULD BE NOW");
     sensorReading TEMP, PH, OXYGEN, TURB;
     readSensors(TEMP, PH, OXYGEN, TURB);
  
     sendSensorData(TEMP, PH, OXYGEN, TURB);
  
     lastSensorTime = now;
  }

  if(now - lastCameraTime >= cameraInterval)
  {
    sendImage();
    lastCameraTime = now;
  }

  //TODO:FEED Feed Logic
  String lastFedStr = db.get("LASTFED");
  int month, day, year, hour, minute;

  sscanf(lastFedStr.c_str(), "%d/%d/%d %d:%d",
         &day, &month, &year, &hour, &minute);

  DateTime lastFedTime(year, month, day, hour, minute, 0);

  int intervalHours = db.get("INTERVAL").toInt();

  Serial.println('GotHere');
  if((realTimeNow.unixtime() - lastFedTime.unixtime()) >= (intervalHours * 3600) && rtcOK) {
    Serial.println("Should Feed");

    int numRotate = db.get("FEEDROTATIONS").toInt();
    if(numRotate < 1)
      numRotate = 1;

    feed(numRotate);

    DateTime newLastFed = realTimeNow;
    
    char buf[20];
    snprintf(buf, sizeof(buf), "%02d/%02d/%04d %02d:%02d",
             newLastFed.day(),
             newLastFed.month(),
             newLastFed.year(),
             newLastFed.hour(),
             newLastFed.minute());

    db.set("LASTFED", String(buf));

    delay(5000);
    getFeedInfo();
  }
}