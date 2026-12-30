using System;

namespace SimpleParser
{
    public class Device
    {
        public int Id { get; set; }          // id прибора (внешний ключ = OwenDevice.Id)
        public double Latitude { get; set; }
        public double Longitude { get; set; }
        public DateTime StartWorkTime { get; set; }
    }

    public class Sensor
    {
        public int Id { get; set; }          // id датчика 
        public string Substance { get; set; } // "CO", "SO2", "NO2", "PM2.5"
        public double MinNormal { get; set; } // мин измерения
        public double MaxNormal { get; set; } // макс измерения
        public double Precision { get; set; } // точность (например, 0.1)
    }

    public class Measurement
    {
        public int Id { get; set; }           // автоинкремент
        public int SensorId { get; set; }     // FK -> Sensor.Id
        public int DeviceId { get; set; }     // FK -> Device.Id
        public DateTime Date { get; set; }
        public TimeSpan Time { get; set; }      // только время
        public double Value { get; set; }
    }
}