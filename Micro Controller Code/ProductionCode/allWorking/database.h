#ifndef database_H
#define database_H

#include <Arduino.h>
#include <SD.h>

//Used to make a very simplified DB for the sd card to store singular values with keys

class database {
public:
    database(const char* filename);

    bool begin();

    // schema management
    bool initSchema(const char* headerLine);

    // write/update value by key (first column)
    bool set(const String& key, const String& value);

    // read value by key
    String get(const String& key);

private:
    const char* _filename;
    bool _ready = false;

    File openFile(uint8_t mode);
    bool rewriteFile(String newContent);
};

extern database db;

#endif
