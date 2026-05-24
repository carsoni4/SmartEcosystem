#include <OneWire.h>
#include <DallasTemperature.h>
#include "DFRobot_PH.h"
#include <EEPROM.h>
#include <Wifi.h>

#define TEMP_PIN 3
#define PH_PIN A0
#define TURB_PIN A1
#define DO_PIN A2 
#define CAL1_V 1600 //calibration voltage in mV
#define CAL1_T 25 //Temperature at calibration in C

//Wifi Config
const char* ssid = "Cyclone!";
const char* password = "Power!!!";

//Server Config
const char* server = "163.192.223.121";
const int port = 5000;
const char* tempPath = "/temperature";
const char* phPath = "/ph";
const char* turbPath = "/turb";
const char* oxygen = "/oxygen";

float tempC, tempF, phV, phValue, turbV, DOvoltage, vSat, DO_Value;
uint16_t phADC, turbADC, DOadc, tIndex;
String turb;

// This is a table of the saturated dissolved oxygen values for every temperature from 0 to 41 C
const uint16_t DO_Table[41] = {
  14460, 14220, 13820, 13440, 13090, 12740, 12420, 12110, 11810, 11530,
  11260, 11010, 10770, 10530, 10300, 10080, 9860, 9660, 9460, 9270,
  9080, 8900, 8730, 8570, 8410, 8250, 8110, 7960, 7820, 7690,
  7560, 7430, 7300, 7180, 7070, 6950, 6840, 6730, 6630, 6530, 6410
};

DFRobot_PH ph;

OneWire oneWire(TEMP_PIN);
DallasTemperature sensors(&oneWire);

void setup() {
  Serial.begin(9600); 
  sensors.begin();
  ph.begin();

  Serial.println("Connecting to wifi...");
  WiFi.begin(ssid, password);
  while (WiFi.status != WL_CONNECTED) {
    delay(500);
    Serial.print(".");
  }
  Serial.println("\nWifi connected");
  Serial.println(WiFi.localIP());
}

void loop() {
  sensors.requestTemperatures();
  tempC = sensors.getTempCByIndex(0);
  tempF = sensors.getTempFByIndex(0);

  //DOadc = analogRead(DO_PIN);
  //DOvoltage = (DOadc * 5000.0) / 1023.0;
  DOvoltage = 2500; // Since we cant actually use the DO sensor yet, just pretend its at 2.5V
  tIndex = (uint8_t)round(tempC); // round the temp to nearest integer because the array above uses integer indices
  if (tIndex > 40) tIndex = 40;
  vSat = CAL1_V + 35.0 * tempC - 35.0 * CAL1_T;
  DO_Value = DOvoltage * DO_Table[tIndex] / vSat;

  ph.calibration(phV,tempC); 
  phADC = analogRead(PH_PIN);
  phV = (phADC * 5000.0)/1023.0;
  phValue = ph.readPH(phV,tempC);
  
  turbADC = analogRead(TURB_PIN);
  turbV = (turbADC * 5.0)/1023.0;

  if (turbADC >= 600 && turbADC <= 1023)
    turb = "LOW";
  else if (turbADC >= 300 && turbADC < 599)
    turb = "MED";
  else
    turb = "HIGH";

  //Can remove this when we verify it is working
  Serial.print("DO(mg/L):");
  Serial.print(DO_Value / 1000);
  Serial.print(" | ADC:");
  Serial.print(DOadc);
  
  Serial.print(" | pH:");
  Serial.print(phValue);
  
  Serial.print(" | TempC:");
  Serial.print(tempC);
  Serial.print(" | TempF:");
  Serial.print(tempF);
  
  Serial.print(" | TurbADC:");
  Serial.print(turbADC);
  Serial.print(" | TurbV:");
  Serial.print(turbV);
  Serial.print(" | Turb:");
  Serial.println(turb);



  String postData = "{";
  postData += "\"phValue\":" + String(phValue, 2) + ",";
  postData += "\"turbValue\":" + String(turbV, 2) + ",";
  postData += "\"oxygenValue\":" + String(DO_Value / 1000, 2) + ",";
  postData += "\"tempValue\":" + String(tempC, 2);
  postData += "}";

  if (client.connect(server, port)) {
    client.println("POST /post HTTP/1.1");
    client.println("Host: " + String(server));
    client.println("Content-Type: application/json");
    client.print("Content-Length: ");
    client.println(postData.length());
    client.println();
    client.print(postData);
  }
  
  delay(10000);
}