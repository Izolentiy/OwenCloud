using System;
using System.Collections.Generic;
using System.Data.SQLite;
using System.IO;
using System.Windows.Forms;

namespace SimpleParser
{
    public class DatabaseHelper
    {
        private readonly string _connectionString;

        public DatabaseHelper()
        {
            string dbPath = Path.Combine(Application.StartupPath, "AirQuality.db");
            _connectionString = $"Data Source={dbPath};Version=3;";
            InitializeDatabase();
        }

        private void InitializeDatabase()
        {
            using (var conn = new SQLiteConnection(_connectionString))
            {
                conn.Open();

                string sqlDevices = @"
                    CREATE TABLE IF NOT EXISTS Devices (
                        Id INTEGER PRIMARY KEY,
                        Latitude REAL NOT NULL,
                        Longitude REAL NOT NULL,
                        StartWorkTime TEXT NOT NULL
                    )";
                using (var cmd = new SQLiteCommand(sqlDevices, conn))
                    cmd.ExecuteNonQuery();

                string sqlSensors = @"
                    CREATE TABLE IF NOT EXISTS Sensors (
                        Id INTEGER PRIMARY KEY AUTOINCREMENT,
                        Substance TEXT NOT NULL UNIQUE,
                        MinNormal REAL NOT NULL,
                        MaxNormal REAL NOT NULL,
                        Precision REAL NOT NULL
                    )";
                using (var cmd = new SQLiteCommand(sqlSensors, conn))
                    cmd.ExecuteNonQuery();

                string sqlMeasurements = @"
                    CREATE TABLE IF NOT EXISTS Measurements (
                        Id INTEGER PRIMARY KEY AUTOINCREMENT,
                        SensorId INTEGER NOT NULL,
                        DeviceId INTEGER NOT NULL,
                        Date TEXT NOT NULL,
                        Time TEXT NOT NULL,
                        Value REAL NOT NULL,
                        FOREIGN KEY(SensorId) REFERENCES Sensors(Id),
                        FOREIGN KEY(DeviceId) REFERENCES Devices(Id)
                    )";
                using (var cmd = new SQLiteCommand(sqlMeasurements, conn))
                    cmd.ExecuteNonQuery();

                EnsureDefaultSensors(conn);
                EnsureTestDevices(conn);
            }
        }

        public void SaveMeasurement(int sensorId, int deviceId, DateTime date, TimeSpan time, double value)
        {
            using (var conn = new SQLiteConnection(_connectionString))
            {
                conn.Open();

                using (var transaction = conn.BeginTransaction())
                {
                    // 1. Удаляем ранее накопленные дубликаты
                    string cleanupSql = @"
                DELETE FROM Measurements
                WHERE rowid NOT IN (
                    SELECT MIN(rowid)
                    FROM Measurements
                    GROUP BY SensorId, DeviceId, Date, Time
                );";

                    using (var cleanupCmd = new SQLiteCommand(cleanupSql, conn, transaction))
                    {
                        cleanupCmd.ExecuteNonQuery();
                    }

                    // 2. Создаём уникальный индекс
                    string indexSql = @"
                CREATE UNIQUE INDEX IF NOT EXISTS idx_measurements_unique
                ON Measurements (SensorId, DeviceId, Date, Time);";

                    using (var indexCmd = new SQLiteCommand(indexSql, conn, transaction))
                    {
                        indexCmd.ExecuteNonQuery();
                    }

                    // 3. Сохраняем измерение, если его ещё нет
                    string sql = @"
                INSERT OR IGNORE INTO Measurements
                (SensorId, DeviceId, Date, Time, Value)
                VALUES (@sid, @did, @date, @time, @val);";

                    using (var cmd = new SQLiteCommand(sql, conn, transaction))
                    {
                        cmd.Parameters.AddWithValue("@sid", sensorId);
                        cmd.Parameters.AddWithValue("@did", deviceId);
                        cmd.Parameters.AddWithValue("@date", date.ToString("yyyy-MM-dd"));
                        cmd.Parameters.AddWithValue("@time", time.ToString(@"hh\:mm\:ss"));
                        cmd.Parameters.AddWithValue("@val", value);

                        cmd.ExecuteNonQuery();
                    }

                    transaction.Commit();
                }
            }
        }

        private void EnsureTestDevices(SQLiteConnection conn)
        {
            string sql1 = @"INSERT OR IGNORE INTO Devices (Id, Latitude, Longitude, StartWorkTime)
                    VALUES (-1, 0.0, 0.0, '2024-01-01T00:00:00')";
            using (var cmd = new SQLiteCommand(sql1, conn))
                cmd.ExecuteNonQuery();

            string sql2 = @"INSERT OR IGNORE INTO Devices (Id, Latitude, Longitude, StartWorkTime)
                    VALUES (-2, 55.7558, 37.6173, '2024-01-01T00:00:00')";
            using (var cmd = new SQLiteCommand(sql2, conn))
                cmd.ExecuteNonQuery();
        }

        private void EnsureDefaultSensors(SQLiteConnection conn)
        {
            var sensors = new[]
            {
                new { Substance = "CO",          Min = 0.0,   Max = 400.0,  Precision = 0.1  },
                new { Substance = "SO2",         Min = 0.0,   Max = 20.0,   Precision = 0.01 },
                new { Substance = "NO2",         Min = 0.0,   Max = 40.0,   Precision = 0.01 },
                new { Substance = "PM2.5",       Min = 0.0,   Max = 12.0,   Precision = 0.1  },
                new { Substance = "Температура", Min = -40.0, Max = 60.0,   Precision = 0.1  },
                new { Substance = "Влажность",   Min = 0.0,   Max = 100.0,  Precision = 0.1  }
            };
            foreach (var s in sensors)
            {
                string checkSql = "SELECT COUNT(*) FROM Sensors WHERE Substance = @sub";
                using (var cmd = new SQLiteCommand(checkSql, conn))
                {
                    cmd.Parameters.AddWithValue("@sub", s.Substance);
                    long exists = (long)cmd.ExecuteScalar();
                    if (exists == 0)
                    {
                        string insertSql = @"
                            INSERT INTO Sensors (Substance, MinNormal, MaxNormal, Precision)
                            VALUES (@sub, @min, @max, @prec)";
                        using (var ins = new SQLiteCommand(insertSql, conn))
                        {
                            ins.Parameters.AddWithValue("@sub", s.Substance);
                            ins.Parameters.AddWithValue("@min", s.Min);
                            ins.Parameters.AddWithValue("@max", s.Max);
                            ins.Parameters.AddWithValue("@prec", s.Precision);
                            ins.ExecuteNonQuery();
                        }
                    }
                }
            }
        }

        public void RegisterDevice(int deviceId, double lat, double lng, DateTime startTime)
        {
            using (var conn = new SQLiteConnection(_connectionString))
            {
                conn.Open();
                string sql = @"INSERT OR REPLACE INTO Devices (Id, Latitude, Longitude, StartWorkTime)
                               VALUES (@id, @lat, @lng, @time)";
                using (var cmd = new SQLiteCommand(sql, conn))
                {
                    cmd.Parameters.AddWithValue("@id", deviceId);
                    cmd.Parameters.AddWithValue("@lat", lat);
                    cmd.Parameters.AddWithValue("@lng", lng);
                    cmd.Parameters.AddWithValue("@time", startTime.ToString("o"));
                    cmd.ExecuteNonQuery();
                }
            }
        }

        public (double Latitude, double Longitude) GetDeviceLocation(int deviceId)
        {
            using (var conn = new SQLiteConnection(_connectionString))
            {
                conn.Open();
                string sql = "SELECT Latitude, Longitude FROM Devices WHERE Id = @id";
                using (var cmd = new SQLiteCommand(sql, conn))
                {
                    cmd.Parameters.AddWithValue("@id", deviceId);
                    using (var reader = cmd.ExecuteReader())
                    {
                        if (reader.Read())
                            return (reader.GetDouble(0), reader.GetDouble(1));
                    }
                }
            }
            return (0, 0);
        }

        public int? GetSensorId(string substance)
        {
            using (var conn = new SQLiteConnection(_connectionString))
            {
                conn.Open();
                string sql = "SELECT Id FROM Sensors WHERE Substance = @sub";
                using (var cmd = new SQLiteCommand(sql, conn))
                {
                    cmd.Parameters.AddWithValue("@sub", substance);
                    var result = cmd.ExecuteScalar();
                    return result != null ? Convert.ToInt32(result) : (int?)null;
                }
            }
        }

        public List<MeasurementHistoryItem> GetLastMeasurements(int deviceId, int limit = 100)
        {
            var result = new List<MeasurementHistoryItem>();
            using (var conn = new SQLiteConnection(_connectionString))
            {
                conn.Open();
                string sql = @"
                    SELECT m.Date, m.Time, s.Substance, m.Value
                    FROM Measurements m
                    JOIN Sensors s ON m.SensorId = s.Id
                    WHERE m.DeviceId = @did
                    ORDER BY m.Date DESC, m.Time DESC
                    LIMIT @lim";
                using (var cmd = new SQLiteCommand(sql, conn))
                {
                    cmd.Parameters.AddWithValue("@did", deviceId);
                    cmd.Parameters.AddWithValue("@lim", limit);
                    using (var reader = cmd.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            DateTime date = DateTime.Parse(reader.GetString(0));
                            TimeSpan time = TimeSpan.Parse(reader.GetString(1));
                            result.Add(new MeasurementHistoryItem
                            {
                                Timestamp = date.Add(time),
                                Substance = reader.GetString(2),
                                Value = reader.GetDouble(3)
                            });
                        }
                    }
                }
            }
            return result;
        }

        public List<MeasurementHistoryItem> GetMeasurementsByDateRange(int deviceId, DateTime fromDate, DateTime toDate, int limit = 1000)
        {
            var result = new List<MeasurementHistoryItem>();
            using (var conn = new SQLiteConnection(_connectionString))
            {
                conn.Open();
                string sql = @"
                    SELECT m.Date, m.Time, s.Substance, m.Value
                    FROM Measurements m
                    JOIN Sensors s ON m.SensorId = s.Id
                    WHERE m.DeviceId = @did
                        AND m.Date >= @from AND m.Date <= @to
                    ORDER BY m.Date DESC, m.Time DESC
                    LIMIT @lim";
                using (var cmd = new SQLiteCommand(sql, conn))
                {
                    cmd.Parameters.AddWithValue("@did", deviceId);
                    cmd.Parameters.AddWithValue("@from", fromDate.ToString("yyyy-MM-dd"));
                    cmd.Parameters.AddWithValue("@to", toDate.ToString("yyyy-MM-dd"));
                    cmd.Parameters.AddWithValue("@lim", limit);
                    using (var reader = cmd.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            DateTime date = DateTime.Parse(reader.GetString(0));
                            TimeSpan time = TimeSpan.Parse(reader.GetString(1));
                            result.Add(new MeasurementHistoryItem
                            {
                                Timestamp = date.Add(time),
                                Substance = reader.GetString(2),
                                Value = reader.GetDouble(3)
                            });
                        }
                    }
                }
            }
            return result;
        }

        public List<MeasurementHistoryItem> GetMeasurementsByDateAndHourRange(
            int deviceId, DateTime fromDate, DateTime toDate, int? hourFrom, int? hourTo, int limit = 5000)
        {
            var result = new List<MeasurementHistoryItem>();
            using (var conn = new SQLiteConnection(_connectionString))
            {
                conn.Open();
                string sql = @"
                    SELECT m.Date, m.Time, s.Substance, m.Value
                    FROM Measurements m
                    JOIN Sensors s ON m.SensorId = s.Id
                    WHERE m.DeviceId = @did
                        AND m.Date >= @from AND m.Date <= @to";
                if (hourFrom.HasValue && hourTo.HasValue)
                    sql += " AND CAST(strftime('%H', m.Time) AS INTEGER) BETWEEN @hourFrom AND @hourTo";
                sql += " ORDER BY m.Date DESC, m.Time DESC";
                using (var cmd = new SQLiteCommand(sql, conn))
                {
                    cmd.Parameters.AddWithValue("@did", deviceId);
                    cmd.Parameters.AddWithValue("@from", fromDate.ToString("yyyy-MM-dd"));
                    cmd.Parameters.AddWithValue("@to", toDate.ToString("yyyy-MM-dd"));
                    if (hourFrom.HasValue && hourTo.HasValue)
                    {
                        cmd.Parameters.AddWithValue("@hourFrom", hourFrom.Value);
                        cmd.Parameters.AddWithValue("@hourTo", hourTo.Value);
                    }
                    //cmd.Parameters.AddWithValue("@lim", limit);
                    using (var reader = cmd.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            DateTime date = DateTime.Parse(reader.GetString(0));
                            TimeSpan time = TimeSpan.Parse(reader.GetString(1));
                            result.Add(new MeasurementHistoryItem
                            {
                                Timestamp = date.Add(time),
                                Substance = reader.GetString(2),
                                Value = reader.GetDouble(3)
                            });
                        }
                    }
                }
            }
            return result;
        }

        public List<(DateTime Date, double AvgValue)> GetDailyAverages(int deviceId, string substance, DateTime fromDate, DateTime toDate)
        {
            var result = new List<(DateTime, double)>();
            using (var conn = new SQLiteConnection(_connectionString))
            {
                conn.Open();
                string sql = @"
                    SELECT m.Date, AVG(m.Value) as AvgValue
                    FROM Measurements m
                    JOIN Sensors s ON m.SensorId = s.Id
                    WHERE m.DeviceId = @did
                        AND s.Substance = @sub
                        AND m.Date >= @from AND m.Date <= @to
                    GROUP BY m.Date
                    ORDER BY m.Date";
                using (var cmd = new SQLiteCommand(sql, conn))
                {
                    cmd.Parameters.AddWithValue("@did", deviceId);
                    cmd.Parameters.AddWithValue("@sub", substance);
                    cmd.Parameters.AddWithValue("@from", fromDate.ToString("yyyy-MM-dd"));
                    cmd.Parameters.AddWithValue("@to", toDate.ToString("yyyy-MM-dd"));
                    using (var reader = cmd.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            DateTime date = DateTime.Parse(reader.GetString(0));
                            double avg = reader.GetDouble(1);
                            result.Add((date, avg));
                        }
                    }
                }
            }
            return result;
        }

        public List<(DateTime HourStart, double AvgValue)> GetHourlyAverages(int deviceId, string substance, DateTime fromDate, DateTime toDate)
        {
            var result = new List<(DateTime, double)>();
            using (var conn = new SQLiteConnection(_connectionString))
            {
                conn.Open();
                string sql = @"
                    SELECT m.Date, m.Time, AVG(m.Value) as AvgValue
                    FROM Measurements m
                    JOIN Sensors s ON m.SensorId = s.Id
                    WHERE m.DeviceId = @did
                        AND s.Substance = @sub
                        AND m.Date >= @from AND m.Date <= @to
                    GROUP BY m.Date, CAST(strftime('%H', m.Time) AS INTEGER)
                    ORDER BY m.Date, CAST(strftime('%H', m.Time) AS INTEGER)";
                using (var cmd = new SQLiteCommand(sql, conn))
                {
                    cmd.Parameters.AddWithValue("@did", deviceId);
                    cmd.Parameters.AddWithValue("@sub", substance);
                    cmd.Parameters.AddWithValue("@from", fromDate.ToString("yyyy-MM-dd"));
                    cmd.Parameters.AddWithValue("@to", toDate.ToString("yyyy-MM-dd"));
                    using (var reader = cmd.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            DateTime date = DateTime.Parse(reader.GetString(0));
                            TimeSpan time = TimeSpan.Parse(reader.GetString(1));
                            DateTime hourStart = date.Date.AddHours(time.Hours);
                            double avg = reader.GetDouble(2);
                            result.Add((hourStart, avg));
                        }
                    }
                }
            }
            return result;
        }
    }

    public class MeasurementHistoryItem
    {
        public DateTime Timestamp { get; set; }
        public string Substance { get; set; }
        public double Value { get; set; }
    }
}