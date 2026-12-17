using ClosedXML.Excel;
using DocumentFormat.OpenXml.Spreadsheet;
using WindForecastAllocationSolution;


namespace WindFarmForecast
{
    public class Program
    {
        static void Main(string[] args)
        {
            try
            {
                //Get Input File Path
                Console.WriteLine("Enter the complete path of the input Excel file (including filename and .xlsx extension):");
                string inputfilePath = Console.ReadLine() ?? string.Empty;

                // Validate Input File Path 
                if (!File.Exists(inputfilePath))
                {
                    Console.WriteLine("Error: Input file does not exist.");
                    return;
                }

                Console.WriteLine("\n" + new string('-', 100));

                //Initiate Lists
                List<WindFarm> windFarms = new List<WindFarm>();
                List<ZonalForecast> zonalForecasts = new List<ZonalForecast>();
                GeographicalForecast geographicalForecast = new GeographicalForecast();

                //Read the input excel file - Wind_Forecast_Sample_Data.xlsx
                Console.WriteLine("Reading input file...");
                ExcelParser.ReadInputFile(inputfilePath, out windFarms, out zonalForecasts, out geographicalForecast);
                Console.WriteLine("Input file read successfully.");

                Console.WriteLine("\n" + new string('-', 100));

                //Optimization Algorithm to find the optimized farm's forecast value
                double farmWeight = 1; double zonalWeight = 4;
                Console.WriteLine($"Initiating wind forecast optimization (Farm Weight: {farmWeight}, Zonal Weight: {zonalWeight})...");
                WindForecastOptimization.GenerateOptimalForecast(windFarms, zonalForecasts, geographicalForecast, farmWeight, zonalWeight);
                Console.WriteLine($"Wind forecast optimization completed successfully (Farm Weight: {farmWeight}, Zonal Weight: {zonalWeight}).");

                Console.WriteLine("\n" + new string('-', 100));

                // Get Output folder Path
                Console.WriteLine("Enter the output folder path:");
                string outputFolderPath = Console.ReadLine()?.Trim() ?? string.Empty;

                if (!Directory.Exists(outputFolderPath))
                {
                    Console.WriteLine("Error: Output folder does not exist.");
                    return;
                }
                string timestamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
                string outputfilePath = Path.Combine(outputFolderPath, $"Wind_Forecast_Results_{farmWeight}_{zonalWeight}_{timestamp}.xlsx");

                Console.WriteLine("\n" + new string('-', 100));

                //Write the Results to Output File
                ExcelParser.WriteOutputFile(windFarms, zonalForecasts, geographicalForecast.Total_Forecast_MW.Value, farmWeight, zonalWeight, outputfilePath);
                Console.WriteLine("Wind forecast optimization completed successfully.");
                Console.WriteLine($"Please check the output folder for the results file: {outputfilePath}");

                Console.WriteLine("\n" + new string('-', 100));
            }
            catch(Exception ex)
            {
                Console.WriteLine("\n" + new string('-', 100));
                Console.WriteLine($"Error: {ex.Message}");
                Console.WriteLine("\n" + new string('-', 100));
                Console.WriteLine("Forecast optimization failed.");
                Console.WriteLine("\n" + new string('-', 100));
            }
        }
    }
}