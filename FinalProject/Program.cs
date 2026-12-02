using System;
using System.IO;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Tasks;

// declaring variables for recommendationt table

public class DailyData
{
    [JsonPropertyName("time")]
    public string[] Time { get; set; }

    [JsonPropertyName("temperature_2m_max")]
    public double[] TemperatureMax { get; set; }

    [JsonPropertyName("temperature_2m_min")]
    public double[] TemperatureMin { get; set; }

    [JsonPropertyName("precipitation_probability_max")]
    public int[] PrecipitationProbabilityMax { get; set; }

    [JsonPropertyName("wind_speed_10m_max")]
    public double[] WindSpeedMax { get; set; }
}

// retrieving daily data

public class WeatherResponse
{
    [JsonPropertyName("daily")]
    public DailyData Daily { get; set; }
}

// declaring variables for recommendation messages and margins for determining recommendation results/reasons

public class DailyForecast
{
    public string Date { get; }
    public double High { get; }
    public double Low { get; }
    public int RainChance { get; }
    public double Wind { get; }
    public string Result { get; private set; }
    public string Reason { get; private set; }

    // if any of these factors fall outside the margins, the day will not be recommended
    private const double TempHardMargin = 10;  // degrees F
    private const int RainHardMargin = 20;     // percentage points
    private const double WindHardMargin = 10;  // mph

    // initializing the properties of the daily forecast with the values retrieved from the API

    public DailyForecast(string date, double high, double low, int rain, double wind)
    {
        Date = date;
        High = high;
        Low = low;
        RainChance = rain;
        Wind = wind;
    }

    // determins whether the day is recommended, acceptable, or not recommended based on the user's preferences and the weather data

    public void Evaluate(double minTemp, double maxTemp, int maxRain, double maxWind)
    {
        // Each factor against the user's preference

        bool tempOk = Low >= minTemp && High <= maxTemp;
        bool rainOk = RainChance <= maxRain;
        bool windOk = Wind <= maxWind;

        // Any factor far outside the preference
        bool farOff = Low < minTemp - TempHardMargin
                   || High > maxTemp + TempHardMargin
                   || RainChance > maxRain + RainHardMargin
                   || Wind > maxWind + WindHardMargin;

        // determining the reasons for the results

        string problems = "";
        if (!tempOk) problems += "temperature outside your range; ";
        if (!rainOk) problems += $"rain chance {RainChance}% is above {maxRain}%; ";
        if (!windOk) problems += $"wind {Wind} mph is above {maxWind} mph; ";

        if (tempOk && rainOk && windOk)
        {
            Result = "Recommended";
            Reason = "Temperature, rain, and wind are all within your preferences.";
        }
        else if (farOff)
        {
            Result = "Not Recommended";
            Reason = problems.TrimEnd();
        }
        else
        {
            Result = "Acceptable";
            Reason = problems.TrimEnd();
        }
    }
}

// running the actual application program

public class Program
{
    static readonly HttpClient client = new HttpClient();

    // determining the coordinates of the three locations beforehand

    static readonly string[] CityNames = { "Norman, Oklahoma", "Dallas, Texas", "Denver, Colorado" };
    static readonly string[] CityLatitudes = { "35.22", "32.78", "39.74" };
    static readonly string[] CityLongitudes = { "-97.44", "-96.80", "-104.99" };

    static async Task Main()
    {
        bool keepGoing = true;

        while (keepGoing)
        {
            Console.WriteLine();
            Console.WriteLine("======== SMART OUTDOOR ACTIVITY PLANNER ========");
            Console.WriteLine();

            // writes out the three cities and prompts the user to select one

            Console.WriteLine("Select a location:");
            for (int i = 0; i < CityNames.Length; i++)
            {
                Console.WriteLine($"{i + 1}. {CityNames[i]}");
            }

            Console.Write("Enter your choice: ");
            int choice = Convert.ToInt32(Console.ReadLine());

            if (choice < 1 || choice > CityNames.Length)
            {
                Console.WriteLine("That is not one of the options.");
                keepGoing = AskYesNo("Try again? (Y/N): ");
                continue;
            }

            int cityIndex = choice - 1;
            string city = CityNames[cityIndex];

            // asks and declares the outdoor activity

            Console.Write("Enter your outdoor activity: ");
            string activity = Console.ReadLine();

            // asks for the user's preferences and declares them

            Console.Write("Preferred minimum temperature (F): ");
            double minTemp = Convert.ToDouble(Console.ReadLine());
            Console.Write("Preferred maximum temperature (F): ");
            double maxTemp = Convert.ToDouble(Console.ReadLine());
            Console.Write("Maximum precipitation probability (%): ");
            int maxRain = Convert.ToInt32(Console.ReadLine());
            Console.Write("Maximum wind speed (mph): ");
            double maxWind = Convert.ToDouble(Console.ReadLine());

            // (ISSUE REVISED #1) figures out problems if the user inputs values that will not work for their specific prompts

            string problem = null;
            if (string.IsNullOrWhiteSpace(activity))
                problem = "Please enter an activity name.";
            else if (minTemp > maxTemp)
                problem = "Minimum temperature cannot be higher than maximum temperature.";
            else if (maxRain < 0 || maxRain > 100)
                problem = "Precipitation probability must be between 0 and 100.";
            else if (maxWind < 0)
                problem = "Wind speed cannot be negative.";

            if (problem != null)
            {
                Console.WriteLine(problem);
                keepGoing = AskYesNo("Try again? (Y/N): ");
                continue;
            }

            // adds loading message and retrieves the weather forecast from the API

            Console.WriteLine();
            Console.WriteLine("Retrieving weather forecast...");

            // retrieves data from open API using the coordinates of the selected city and the user's preferences

            string url = "https://api.open-meteo.com/v1/forecast?latitude=" + CityLatitudes[cityIndex]
                + "&longitude=" + CityLongitudes[cityIndex]
                + "&daily=temperature_2m_max,temperature_2m_min,precipitation_probability_max,wind_speed_10m_max"
                + "&temperature_unit=fahrenheit&wind_speed_unit=mph&timezone=auto&forecast_days=7";

            // (ISSUE REVISED #2) adds try/catch block to handle any exceptions that may occur when retrieving the weather forecast from the API

            WeatherResponse report = null;
            try
            {
                string json = await client.GetStringAsync(url);
                report = JsonSerializer.Deserialize<WeatherResponse>(json);
            }

            catch (Exception ex)
            {
                Console.WriteLine($"Unable to retrieve weather forecast: {ex.Message}");
            }

            if (report == null || report.Daily == null)
            {
                keepGoing = AskYesNo("Try again? (Y/N): ");
                continue;
            }

            // builds the weather report

            DailyData data = report.Daily;
            DailyForecast[] days = new DailyForecast[data.Time.Length];
            for (int i = 0; i < days.Length; i++)
            {
                days[i] = new DailyForecast(
                    data.Time[i],
                    data.TemperatureMax[i],
                    data.TemperatureMin[i],
                    data.PrecipitationProbabilityMax[i],
                    data.WindSpeedMax[i]);

                days[i].Evaluate(minTemp, maxTemp, maxRain, maxWind);
            }

            // shows the weather report

            Console.WriteLine("Evaluating your preferences...");
            string reportText = BuildReport(city, activity, minTemp, maxTemp, maxRain, maxWind, days);
            Console.WriteLine();
            Console.Write(reportText);

            // asks whether the user wants to save the report to a text file and saves it if they do

            if (AskYesNo("Would you like to save this report? (Y/N): "))
            {
                File.WriteAllText("WeatherReport.txt", reportText);   // overwrites any earlier save
                Console.WriteLine("Report saved to WeatherReport.txt.");
            }

            // asks the user if they want to evaluate another activity and continues or ends the program

            keepGoing = AskYesNo("Would you like to evaluate another activity? (Y/N): ");
        }

        Console.WriteLine();
        Console.WriteLine("Thank you for using the Outdoor Activity Planner.");
        Console.WriteLine("Weather data provider: Open-Meteo");
    }

    // Builds the full report text so the console and the saved file match exactly

    static string BuildReport(string city, string activity, double minTemp, double maxTemp,
                              int maxRain, double maxWind, DailyForecast[] days)
    {
        int recommendedCount = 0;
        int acceptableCount = 0;
        int notRecommendedCount = 0;

        StringBuilder sb = new StringBuilder();
        sb.AppendLine($"======== RECOMMENDATION REPORT FOR {city.ToUpper()} ========");
        sb.AppendLine($"Activity: {activity}");
        sb.AppendLine($"Your preferences: {minTemp}-{maxTemp} F, rain max {maxRain}%, wind max {maxWind} mph");
        sb.AppendLine();
        sb.AppendLine(string.Format("{0,-12}{1,-16}{2,-10}{3,-12}{4}",
                      "DATE", "HIGH/LOW (F)", "RAIN(%)", "WIND (mph)", "RESULT"));

        foreach (DailyForecast d in days)
        {
            string highLow = $"{d.High:F0}/{d.Low:F0}";
            sb.AppendLine($"{d.Date,-12}{highLow,-16}{d.RainChance,-10}{d.Wind,-12:F0}{d.Result}");

            if (d.Result == "Recommended")
                recommendedCount++;
            else if (d.Result == "Acceptable")
                acceptableCount++;
            else
                notRecommendedCount++;
        }

        sb.AppendLine();
        sb.AppendLine("-------- RECOMMENDATION SUMMARY --------");
        sb.AppendLine($"Recommended: {recommendedCount} days");
        sb.AppendLine($"Acceptable: {acceptableCount} days");
        sb.AppendLine($"Not Recommended: {notRecommendedCount} days");
        sb.AppendLine();

        sb.AppendLine("Details for Not Recommended and Acceptable:");
        if (acceptableCount + notRecommendedCount == 0)
        {
            sb.AppendLine("None. Every day is Recommended.");
        }
        foreach (DailyForecast d in days)
        {
            if (d.Result != "Recommended")
            {
                sb.AppendLine($"{d.Date} : {d.Result} - {d.Reason}");
            }
        }

        sb.AppendLine();
        sb.AppendLine("Weather data provider: Open-Meteo");
        return sb.ToString();
    }

    // determines whether the user wants to continue or not based on their input

    static bool AskYesNo(string prompt)
    {
        Console.Write(prompt);
        string answer = Console.ReadLine();
        return answer != null && answer.Trim().ToUpper().StartsWith("Y");
    }
}