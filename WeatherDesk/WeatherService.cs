using System;
using System.Collections.Generic;
using System.Globalization;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;

namespace WeatherDesk
{
    public class WeatherService
    {
        private static readonly HttpClient _http = new()
        {
        Timeout = TimeSpan.FromSeconds(10)
            };

        public async Task<WeatherReport> GetWeatherByCityAsync(string cityName)
        {
            if (string.IsNullOrWhiteSpace(cityName))
                throw new ArgumentException("Please enter a city name.");

            string geoUrl = $"https://geocoding-api.open-meteo.com/v1/search?name={Uri.EscapeDataString(cityName.Trim())}&count=1&language=en&format=json";
            string geoJson = await _http.GetStringAsync(geoUrl);
            var geoData = JsonSerializer.Deserialize<GeocodingResponse>(geoJson);

            if (geoData?.Results == null || geoData.Results.Count == 0)
                throw new KeyNotFoundException($"City '{cityName}' was not found.");

            GeoResult place = geoData.Results[0];

            string lat = place.Latitude.ToString(CultureInfo.InvariantCulture);
            string lon = place.Longitude.ToString(CultureInfo.InvariantCulture);

            string forecastUrl =
                $"https://api.open-meteo.com/v1/forecast?latitude={lat}&longitude={lon}" +
                "&current=temperature_2m,relative_humidity_2m,apparent_temperature,weather_code,wind_speed_10m" +
                "&daily=weather_code,temperature_2m_max,temperature_2m_min" +
                "&timezone=auto&forecast_days=5";

            string forecastJson = await _http.GetStringAsync(forecastUrl);
            var data = JsonSerializer.Deserialize<ForecastApiResponse>(forecastJson);

            if (data?.Current == null || data.Daily == null)
                throw new InvalidOperationException("Incomplete weather data received.");

            var report = new WeatherReport
            {
                CityName = place.Name,
                Country = place.Country,
                TemperatureC = data.Current.Temperature2m,
                FeelsLikeC = data.Current.ApparentTemperature,
                Humidity = data.Current.RelativeHumidity2m,
                WindSpeedKmh = data.Current.WindSpeed10m,
                WeatherCode = data.Current.WeatherCode,
                RetrievedAt = DateTime.Now
            };

            for (int i = 0; i < data.Daily.Time.Count; i++)
            {

                report.Forecast.Add(new DailyForecast
                {
                    Date = DateTime.Parse(data.Daily.Time[i], CultureInfo.InvariantCulture),
                    WeatherCode = data.Daily.WeatherCode[i],
                    MaxTempC = data.Daily.TempMax[i],
                    MinTempC = data.Daily.TempMin[i]
                });
            }
            return report;
        }
    }
}
