using System.Data.Common;
using System.Reflection;
using System.Runtime;
using FISHTANKAPI.models;

namespace fishTankAPI.Tests
{
    public class ModelTests
    {
        public static Random rand = new Random();
        int univID = rand.Next();
        double univValue = rand.NextDouble();
        DateTime time = DateTime.UtcNow;

        [Fact]
        public void CanCreateOxygen()
        {
            var oxygen = new Oxygen
            {
                id = univID,
                value = univValue,
                userId = univID,
                timestamp = time,
                deviceId = 1
            };

            Assert.Equal(univID, oxygen.id);
            Assert.Equal(univValue, oxygen.value);
            Assert.Equal(oxygen.userId, univID);
            Assert.Equal(oxygen.timestamp, time);
        }

        [Fact]
        public void CanCreatePH()
        {
            var ph = new PH
            {
                id = univID,
                value = univValue,
                userId = univID,
                timestamp = time,
                deviceId = 1
            };

            Assert.Equal(univID, ph.id);
            Assert.Equal(univValue, ph.value);
            Assert.Equal(ph.userId, univID);
            Assert.Equal(ph.timestamp, time);
        }

        [Fact]
        public void CanCreateTemperature()
        {
            var temperature = new Temperature
            {
                id = univID,
                value = univValue,
                timestamp = time,
                userId = univID,
                deviceId = 1
            };

            Assert.Equal(univID, temperature.id);
            Assert.Equal(univValue, temperature.value);
            Assert.Equal(temperature.userId, univID);
            Assert.Equal(temperature.timestamp, time);
        }

        [Fact]
        public void CanCreateTurb()
        {
            var turb = new Turb
            {
                id = univID,
                value = univValue,
                timestamp = time,
                userId = univID,
                deviceId = 1
            };

            Assert.Equal(univID, turb.id);
            Assert.Equal(univValue, turb.value);
            Assert.Equal(univID, turb.userId);
            Assert.Equal(time, turb.timestamp);
        }

        [Fact]
        public void CanCreateImage()
        {
            var image = new Image
            {
                id = univID,
                base64Image = "thisisatestforstring",
                timestamp = time,
                userId = univID,
                deviceId = 1,
                detections = 0
            };

            Assert.Equal(univID, image.id);
            Assert.Equal("thisisatestforstring", image.base64Image);
            Assert.Equal(image.userId, univID);
            Assert.Equal(image.timestamp, time);
        }

        [Fact]
        public void CanCreateEmailSettingsObj()
        {
            /*var emailSettings = new emailSettings
            {
                From = "Carson",
                SmtpServer = "Irving",
                Username = "Was",
                Password = "Here",
                Port = 110925
            };*/
            //Compare values
            //Assert.Equal("Carson", emailSettings.From);
            //Assert.Equal("Irving", emailSettings.SmtpServer);
            //Assert.Equal("Was", emailSettings.Username);
            //Assert.Equal("Here", emailSettings.Password);
            //Assert.Equal(110925, emailSettings.Port);
        }

        [Fact]
        public void CanCreateFeed()
        {
            Feed feed = new Feed
            {
                id = univID,
                interval = univID,
                rotations = univID,
                deviceId = 1
            };

            Assert.Equal(univID, feed.id);
            Assert.Equal(univID, feed.interval);
            Assert.Equal(univID, feed.rotations);
            Assert.Equal(1, feed.deviceId);
        }

        [Fact]
        public void CanCreateFilterNotification()
        {
            var notification = new filterNotification("Tank A");

            Assert.Equal("FILTER", notification.Type);
            Assert.Contains("Tank A", notification.Message);
            Assert.Contains("\"Type\":\"FILTER\"", notification.toJson());
        }

        [Fact]
        public void CanCreatePhNotification_WithNullReading()
        {
            var notification = new phNotification("Tank A", null);

            Assert.Equal("PH", notification.Type);
            Assert.Contains("NULL", notification.Message);
            Assert.Contains("Tank A", notification.Message);
        }

        [Fact]
        public void CanCreatePhNotification_WithReading()
        {
            var notification = new phNotification("Tank A", 8.4);

            Assert.Equal("PH", notification.Type);
            Assert.Contains("Irregular PH Reading", notification.Message);
            Assert.Contains("8.4", notification.Message);
        }

        [Fact]
        public void CanCreateTurbNotification_WithNullReading()
        {
            var notification = new turbNotification("Tank A", null);

            Assert.Equal("TURB", notification.Type);
            Assert.Contains("NULL", notification.Message);
            Assert.Contains("Tank A", notification.Message);
        }

        [Fact]
        public void CanCreateTurbNotification_WithReading()
        {
            var notification = new turbNotification("Tank A", 3.7);

            Assert.Equal("TURB", notification.Type);
            Assert.Contains("Irregular Turbidity Reading", notification.Message);
            Assert.Contains("3.7", notification.Message);
        }

        [Fact]
        public void CanCreateOxygenNotification_WithNullReading()
        {
            var notification = new oxygenNotification("Tank A", null);

            Assert.Equal("OXYGEN", notification.Type);
            Assert.Contains("NULL", notification.Message);
            Assert.Contains("Tank A", notification.Message);
        }

        [Fact]
        public void CanCreateOxygenNotification_WithReading()
        {
            var notification = new oxygenNotification("Tank A", 7.9);

            Assert.Equal("OXYGEN", notification.Type);
            Assert.Contains("Irregular Oxygen Reading", notification.Message);
            Assert.Contains("7.9", notification.Message);
        }

        [Fact]
        public void CanCreateTemperatureNotification_WithNullReading()
        {
            var notification = new temperatureNotification("Tank A", null);

            Assert.Equal("TEMP", notification.Type);
            Assert.Contains("NULL", notification.Message);
            Assert.Contains("Tank A", notification.Message);
        }

        [Fact]
        public void CanCreateTemperatureNotification_WithReading()
        {
            var notification = new temperatureNotification("Tank A", 81.2);

            Assert.Equal("TEMP", notification.Type);
            Assert.Contains("Irregular Temperature Reading", notification.Message);
            Assert.Contains("81.2", notification.Message);
        }

        [Fact]
        public void CanCreateSdCardNotification()
        {
            var notification = new sdcardNotification("Tank A");

            Assert.Equal("SDCARD", notification.Type);
            Assert.Contains("Tank A", notification.Message);
            Assert.Contains("\"Type\":\"SDCARD\"", notification.toJson());
        }
    }
}
