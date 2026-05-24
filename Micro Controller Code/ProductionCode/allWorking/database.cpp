#include "database.h"
#include "network.h"
#include "config.h"
#include "light.h"
#include <SPI.h>

database db(databaseFileName);

database::database(const char* filename) {
    _filename = filename;
}

bool database::begin() {
    Serial.println();
    Serial.println("database::begin");

    if(_ready) {
        Serial.println("SD already ready");
        return true;
    }

    SPI.begin();

    pinMode(CAMERA_CS, OUTPUT);
    digitalWrite(CAMERA_CS, HIGH);

    pinMode(SD_CS, OUTPUT);
    digitalWrite(SD_CS, HIGH);

    Serial.print("database::begin CAMERA_CS = ");
    Serial.println(CAMERA_CS);

    Serial.print("database::begin SD_CS = ");
    Serial.println(SD_CS);

    Serial.println("Trying SD.begin...");

    if(SD.begin(SD_CS)) {
        Serial.println("SD INIT");
        _ready = true;
        return true;
    }

    // retry if it doesnt work at first
    for(int i = 0; i < 3; ++i) {
        Serial.print("SD retry ");
        Serial.println(i + 1);

        delay(500);

        digitalWrite(CAMERA_CS, HIGH);
        digitalWrite(SD_CS, HIGH);

        if(SD.begin(SD_CS)) {
            Serial.println("\nSD INIT on retry");
            _ready = true;
            return true;
        }
    }

    Serial.println("\nSD INIT FAILED");
    while(1) {
        generalError(NotificationType::SDCARD);
    }
    return false;
}

File database::openFile(const uint8_t mode) {
    digitalWrite(CAMERA_CS, HIGH);
    return SD.open(_filename, mode);
}

bool database::initSchema(const char* headerLine) {
    if(!_ready && !begin()) return false;

    digitalWrite(CAMERA_CS, HIGH);

    if (SD.exists(_filename)) return true;

    File file = openFile(FILE_WRITE);
    if (!file) return false;

    file.println(headerLine);
    file.close();

    return true;
}

bool database::set(const String& key, const String& value) {

    if(!_ready && !begin()) return false;

    digitalWrite(CAMERA_CS, HIGH);
    
    File file = SD.open(_filename);
    if (!file) return false;

    String output = "";
    bool found = false;

    while (file.available()) {
        String line = file.readStringUntil('\n');

        int comma = line.indexOf(',');
        String rowKey = line.substring(0, comma);

        if (rowKey == key) {
            output += key + "," + value + "\n";
            found = true;
        } else {
            output += line + "\n";
        }
    }

    file.close();

    if (!found) {
        output += key + "," + value + "\n";
    }

    return rewriteFile(output);
}

bool database::rewriteFile(String newContent) {
    digitalWrite(CAMERA_CS, HIGH);

    SD.remove(_filename);

    File file = SD.open(_filename, FILE_WRITE);
    if (!file) return false;

    file.print(newContent);
    file.close();

    return true;
}

String database::get(const String& key) {

    if(!_ready && !begin()) return "NULL";

    digitalWrite(CAMERA_CS, HIGH);

    File file = SD.open(_filename);
    if (!file) return "NULL";

    while (file.available()) {
        String line = file.readStringUntil('\n');

        int comma = line.indexOf(',');
        String rowKey = line.substring(0, comma);

        if (rowKey == key) {
            file.close();
            String val = line.substring(comma + 1);
            val.trim();
            return val;
        }
    }

    file.close();
    return "NULL";
}