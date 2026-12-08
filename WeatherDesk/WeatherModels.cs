using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace WeatherDesk
{
    public class WeatherReport
    {
        public string CityName { get; set; } = string.Empty;
        public string Country { get; set; } = string.Empty;
        public double TemperatureC { get; set; }
        public double FeelsLikeC { get; set; }
        public int Humidity { get; set; }
        public double WindSpeedKmh { get; set; }
        public int WeatherCode { get; set; }
        public DateTime RetrievedAt { get; set; }
        public List<DailyForecast> Forecast { get; set; } = new();
    }
    public class DailyForecast
    {
        public DateTime Date { get; set; }
        public double MaxTempC { get; set; }
        public double MinTempC { get; set; }
        public int WeatherCode { get; set; }
    }
    internal class GeocodingResponse
    {
        [JsonPropertyName("results")]
        public List<GeoResult>? Results { get; set; }
    }
    internal class GeoResult
    {
        [JsonPropertyName("name")]
        public string Name { get; set; } = string.Empty;
        [JsonPropertyName("country")]
        public string Country { get; set; } = string.Empty;
        [JsonPropertyName("latitude")]
        public double Latitude { get; set; }
        [JsonPropertyName("longitude")]
        public double Longitude { get; set; }
    }

    internal class  ForecastApiResponse
    {
        [JsonPropertyName("current")]
        public CurrentBlock? Current { get; set; }
        [JsonPropertyName("daily")]
        public DailyBlock? Daily { get; set; }

    }
    internal class  CurrentBlock
    {
        [JsonPropertyName("temperature_2m")]
        public double Temperature2m { get; set; }
        [JsonPropertyName("relative_humidity_2m")]
        public int RelativeHumidity2m { get; set; }
        [JsonPropertyName("apparent_temperature")]
        public double ApparentTemperature { get; set; }
        [JsonPropertyName("weather_code")]
        public int WeatherCode { get; set; }
        [JsonPropertyName("wind_speed_10m")]
        public double WindSpeed10m { get; set; }
    }
    internal class DailyBlock
    {
        [JsonPropertyName("time")]
        public List<string> Time { get; set; } = new();
        [JsonPropertyName("weather_code")]
        public List<int> WeatherCode { get; set; } = new();
        [JsonPropertyName("temperature_2m_max")]
        public List<double> TempMax { get; set; } = new();
        [JsonPropertyName("temperature_2m_min")]
        public List<double> TempMin { get; set; } = new();
    }
  public static class  WeatherCodeMapper
    {
        public static (string Icon, string Description) Describe(int code) => code switch
        {
            0 => ("☀️", "Clear sky"),
            1 or 2 => ("⛅", "Partlty cloudy"),
            3 => ("☁️", "Overcast"),
            45 or 48 => ("🌫️", "Foggy"),
            51 or 53 or 55 => ("🌦️", "Drizzle"),
            61 or 63 or 65 => ("🌧️", "Rain"),
            71 or 73 or 75 => ("❄️", "Snow"),
            80 or 81 or 82 => ("🌦️", "Rain showers"),
            95 or 96 or 99 => ("⛈️", "Thuderstorm"),
            _ => ("🌤️", "Variable")
        };
    }
} 
