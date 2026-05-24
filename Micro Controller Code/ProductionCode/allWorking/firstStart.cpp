#include "config.h"
#include <Arduino.h>
#include "database.h"
#include "network.h"
#include <WiFiS3.h>
#include "light.h"

InitReturnType checkDatabase() {

Serial.println("CHECK");
Serial.flush();
  if(!db.begin()) {
    Serial.println("check1");
    Serial.flush();
    return InitReturnType::NOFILE;
  }
  if(!SD.exists(databaseFileName)) {
    Serial.println("check2");
    Serial.flush();
    return InitReturnType::NOFILE;
  }


  File file = SD.open(databaseFileName);
  if(!file) {
    Serial.println("Check3");
    Serial.flush();
    return InitReturnType::NOFILE;
  }
    

  while(file.available()) {
    String line = file.readStringUntil('\n');

    int comma = line.indexOf(',');
    if(comma == -1)
      continue;

    String rowKey = line.substring(0, comma);
    String value = line.substring(comma + 1);
    value.trim();

    if(rowKey == "INIT") {
      Serial.println("rowkey");
      Serial.flush();
      if(value == "TRUE") {
        Serial.println("TRUE");
        Serial.flush();
        return InitReturnType::INITTRUE;
      }
      if(value == "FALSE") {
        Serial.println("FALSE");
        Serial.flush();
        return InitReturnType::INITFALSE;
      }
      Serial.println("INVALID");
      Serial.flush();
      return InitReturnType::INITINVALID;
    }
  }
  Serial.println("MISSING");
  Serial.flush();
  return InitReturnType::INITMISSING;
}

void initDatabase() {
  Serial.println("INITDB");
  db.initSchema("key,value");
  db.set("INIT", "FALSE");
  db.set("LASTFED", "01/01/2001 14:30");
  db.set("INTERVAL", "24");
  db.set("FEEDROTATIONS", "1");
  db.set("SSID", "");
  db.set("PASS", "");
  db.set("KEY", "");
}

static String urlDecode(const String& input) {
  String decoded = "";
  char temp[] = "0x00";
  for (int i = 0; i < (int)input.length(); i++) {
    if (input[i] == '%' && i + 2 < (int)input.length()) {
      temp[2] = input[i + 1];
      temp[3] = input[i + 2];
      decoded += (char)strtol(temp, NULL, 16);
      i += 2;
    } else if (input[i] == '+') {
      decoded += ' ';
    } else {
      decoded += input[i];
    }
  }
  return decoded;
}

static String extractParam(const String& query, const String& key) {
  String search = key + "=";
  int start = query.indexOf(search);
  if(start < 0) return "";
  start += search.length();
  int end = query.indexOf("&", start);
  if(end < 0) end = query.length();
  return urlDecode(query.substring(start, end));
}

//Blocks until complete
void startAP() {
  int networkCount = WiFi.scanNetworks();
  Serial.println(networkCount);
  int status = WiFi.beginAP(apSSID, apPassword);
  Serial.println(WiFi.localIP());
  if(status != WL_AP_LISTENING) {
    while(1) {
      generalError(NotificationType::SETUP);
    }
  }
  delay(2000);

  WiFiServer apServer(80);
  Serial.println("Before begin");
  Serial.flush();
  apServer.begin();
  Serial.println("Done begin");
  Serial.flush();
  String newSSID        = "";
  String newPassword    = "";
  String newKEY         = "";
  String newInterval    = "24";
  String newFeedRotations = "1";
  String firstFeedTime  = "";   // datetime-local value from form: "YYYY-MM-DDTHH:MM"
  String lastFed        = "";   // computed: firstFeedTime minus INTERVAL hours
  bool setupDone = false;

  while(!setupDone) {
    WiFiClient client = apServer.available();
    if(!client) continue;

    String requestLine = client.readStringUntil('\r');
    client.flush();

    bool isSubmission = requestLine.startsWith("GET /?");
    String query = "";

    if(isSubmission) {
      // BUG FIX: was +2, should be +1 to not skip first char of query string
      int queryStart = requestLine.indexOf("?") + 1;
      int queryEnd   = requestLine.indexOf(" HTTP/");
      query = requestLine.substring(queryStart, queryEnd);

      // BUG FIX: all param names now match the HTML form field names exactly
      newKEY          = extractParam(query, "KEY");
      newSSID         = extractParam(query, "SSID");
      newPassword     = extractParam(query, "PASS");
      newInterval     = extractParam(query, "INTERVAL");
      newFeedRotations = extractParam(query, "FEEDROTATIONS");
      firstFeedTime   = extractParam(query, "FIRSTFEED"); // "YYYY-MM-DDTHH:MM"

      // Convert "YYYY-MM-DDTHH:MM" -> "MM/DD/YYYY HH:MM" and subtract INTERVAL hours
      // to get LASTFED (the moment feeding should have last occurred so next feed = firstFeedTime)
      // Simple string conversion — assumes well-formed datetime-local input
      if(firstFeedTime.length() >= 16) {
        String year  = firstFeedTime.substring(0, 4);
        String month = firstFeedTime.substring(5, 7);
        String day   = firstFeedTime.substring(8, 10);
        String hour  = firstFeedTime.substring(11, 13);
        String minute = firstFeedTime.substring(14, 16);

        int h = hour.toInt();
        int d = day.toInt();
        int intervalHours = newInterval.toInt();

        // Subtract interval hours (simple, handles day rollback)
        h -= intervalHours;
        while(h < 0) {
          h += 24;
          d -= 1;
          if(d < 1) d = 28; // conservative fallback; RTC will correct over time
        }

        char lastFedBuf[20];
        snprintf(lastFedBuf, sizeof(lastFedBuf), "%02d/%s/%s %02d:%s",
                 d, month.c_str(), year.c_str(), h, minute.c_str());
        lastFed = String(lastFedBuf);
      } else {
        lastFed = "01/01/2001 00:00"; // fallback
      }

      // BUG FIX: KEY was extracted but never saved — fixed here
      db.set("KEY",          newKEY);
      db.set("SSID",         newSSID);
      db.set("PASS",         newPassword);
      db.set("INTERVAL",     newInterval);
      db.set("FEEDROTATIONS", newFeedRotations);
      db.set("LASTFED",      lastFed);
      db.set("INIT",         "TRUE");
      setupDone = true;
    }

    // BUG FIX: HTTP response and page rendering moved inside one block so
    // the success/form decision is consistent and client.stop() always runs.
    client.println("HTTP/1.1 200 OK");
    client.println("Content-type:text/html");
    client.println("Connection: close");
    client.println();

    if(setupDone) {
      // ── Success page ─────────────────────────────────────────────────────────
      client.println(
        "<!DOCTYPE html><html><head>"
        "<meta name='viewport' content='width=device-width,initial-scale=1'>"
        "<meta charset='UTF-8'>"
        "<title>Setup Complete</title>"
        "<style>"
        "@import url('https://fonts.googleapis.com/css2?family=DM+Sans:wght@400;500;600&display=swap');"
        "*{box-sizing:border-box;margin:0;padding:0}"
        "body{font-family:'DM Sans',sans-serif;min-height:100vh;"
        "background:linear-gradient(135deg,#0a1628 0%,#0d2137 50%,#0a2820 100%);"
        "display:flex;align-items:center;justify-content:center;padding:20px;}"
        ".card{background:rgba(255,255,255,0.06);border:1px solid rgba(255,255,255,0.12);"
        "border-radius:20px;padding:48px 40px;max-width:420px;width:100%;text-align:center;"
        "backdrop-filter:blur(12px);}"
        ".icon{width:72px;height:72px;background:rgba(29,158,117,0.2);border-radius:50%;"
        "display:flex;align-items:center;justify-content:center;margin:0 auto 24px;"
        "border:1px solid rgba(29,158,117,0.4);font-size:32px;}"
        "h1{color:#e8f5f1;font-size:24px;font-weight:600;margin-bottom:12px;}"
        "p{color:rgba(232,245,241,0.65);font-size:15px;line-height:1.6;margin-bottom:8px;}"
        ".ssid{color:#5dcaa5;font-weight:500;}"
        "</style></head><body>"
        "<div class='card'>"
        "<div class='icon'>&#10003;</div>"
        "<h1>Setup Complete</h1>"
        "<p>Connecting to <span class='ssid'>" + newSSID + "</span></p>"
        "<p>First feeding scheduled for<br><span class='ssid'>" + firstFeedTime + "</span></p>"
        "<p style='margin-top:20px;font-size:13px;opacity:0.5'>You can close this page.</p>"
        "</div></body></html>"
      );

    } else {
      // ── Setup form ───────────────────────────────────────────────────────────
      client.println(
        "<!DOCTYPE html><html><head>"
        "<meta name='viewport' content='width=device-width,initial-scale=1'>"
        "<meta charset='UTF-8'>"
        "<title>Fishtank Setup</title>"
        "<style>"
        "@import url('https://fonts.googleapis.com/css2?family=DM+Sans:wght@400;500;600&display=swap');"
        "*{box-sizing:border-box;margin:0;padding:0}"
        "body{font-family:'DM Sans',sans-serif;min-height:100vh;"
        "background:linear-gradient(135deg,#0a1628 0%,#0d2137 50%,#0a2820 100%);"
        "padding:24px 16px;}"
        ".wrap{max-width:440px;margin:0 auto;}"
        "header{text-align:center;padding:24px 0 32px;}"
        "header h1{color:#e8f5f1;font-size:26px;font-weight:600;letter-spacing:-0.3px;}"
        "header p{color:rgba(232,245,241,0.55);font-size:14px;margin-top:6px;}"
        ".section{background:rgba(255,255,255,0.05);border:1px solid rgba(255,255,255,0.1);"
        "border-radius:16px;padding:20px;margin-bottom:16px;backdrop-filter:blur(8px);}"
        ".section-title{font-size:11px;font-weight:600;letter-spacing:0.08em;text-transform:uppercase;"
        "color:rgba(93,202,165,0.8);margin-bottom:16px;}"
        "label{display:block;font-size:13px;color:rgba(232,245,241,0.6);margin-bottom:6px;margin-top:14px;}"
        "label:first-of-type{margin-top:0;}"
        "input,select{width:100%;padding:11px 14px;border-radius:10px;"
        "background:rgba(255,255,255,0.08);border:1px solid rgba(255,255,255,0.15);"
        "color:#e8f5f1;font-family:inherit;font-size:15px;outline:none;transition:border .2s;}"
        "input:focus,select:focus{border-color:rgba(93,202,165,0.6);}"
        "input::placeholder{color:rgba(232,245,241,0.3);}"
        "select option{background:#0d2137;color:#e8f5f1;}"
        ".hint{font-size:12px;color:rgba(232,245,241,0.35);margin-top:5px;line-height:1.4;}"
        ".row{display:grid;grid-template-columns:1fr 1fr;gap:12px;}"
        "button{width:100%;padding:14px;margin-top:20px;"
        "background:linear-gradient(135deg,#1d9e75,#0f6e56);"
        "color:#fff;border:none;border-radius:12px;font-family:inherit;"
        "font-size:16px;font-weight:600;cursor:pointer;letter-spacing:0.01em;"
        "transition:opacity .15s,transform .1s;}"
        "button:active{opacity:0.85;transform:scale(0.99);}"
        ".fish{display:inline-block;animation:swim 3s ease-in-out infinite alternate;}"
        "@keyframes swim{from{transform:translateX(-4px)}to{transform:translateX(4px)}}"
        "</style></head><body>"
        "<div class='wrap'>"
        "<header>"
        "<h1><span class='fish'>&#x1F41F;</span> Fishtank Setup</h1>"
        "<p>Connect your feeder to Wi&#8209;Fi</p>"
        "</header>"

        "<form action='/' method='GET'>"

        // ── Section 1: Pairing ──────────────────────────────────────────────
        "<div class='section'>"
        "<div class='section-title'>Pairing</div>"
        "<label for='KEY'>Pairing Code</label>"
        "<input type='text' id='KEY' name='KEY' placeholder='Enter code from app' required autocomplete='off'>"
        "</div>"

        // ── Section 2: Wi-Fi ────────────────────────────────────────────────
        "<div class='section'>"
        "<div class='section-title'>Wi&#8209;Fi</div>"
        "<label for='SSID'>Network</label>"
        "<select id='SSID' name='SSID' required>"
        "<option value=''>Select a network...</option>"
      );

      for(int i = 0; i < networkCount; i++) {
        String ssidOpt = String(WiFi.SSID(i));
        client.println("<option value='" + ssidOpt + "'>" + ssidOpt + "</option>");
      }

      client.println(
        "</select>"
        "<label for='PASS'>Password</label>"
        "<input type='password' id='PASS' name='PASS' placeholder='Wi&#8209;Fi password' autocomplete='off'>"
        "</div>"

        // ── Section 3: Feeding schedule ─────────────────────────────────────
        "<div class='section'>"
        "<div class='section-title'>Feeding Schedule</div>"

        "<label for='FIRSTFEED'>First Feeding Time</label>"
        "<input type='datetime-local' id='FIRSTFEED' name='FIRSTFEED' required>"
        "<p class='hint'>The device will calculate when to start based on your interval below.</p>"

        "<div class='row'>"
        "<div>"
        "<label for='INTERVAL'>Interval (hours)</label>"
        "<input type='number' id='INTERVAL' name='INTERVAL' value='24' min='1' max='168' required>"
        "</div>"
        "<div>"
        "<label for='FEEDROTATIONS'>Motor Rotations</label>"
        "<input type='number' id='FEEDROTATIONS' name='FEEDROTATIONS' value='1' min='1' max='20' required>"
        "</div>"
        "</div>"
        "<p class='hint'>Rotations controls how much food is dispensed per feeding.</p>"
        "</div>"

        "<button type='submit'>Save &amp; Connect &#x2192;</button>"
        "</form>"
        "</div>"
        "</body></html>"
      );
    }

    client.println();
    client.stop();
  }

  Serial.println("Shutting down AP...");
  WiFi.end();
  delay(1000);
  Serial.println("Connecting To Wifi");
  connectToWifi(true);
  Serial.println("Done connecting to wifi");
  delay(1000);

  String pairingCodeFinal = db.get("KEY");
  Serial.println(pairingCodeFinal);
  Serial.println("Pairing with code above");
  Serial.flush();
  pairDevice(pairingCodeFinal);
  Serial.println("Done Pairing");
}