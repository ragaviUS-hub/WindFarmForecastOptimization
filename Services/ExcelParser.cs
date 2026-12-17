using ClosedXML.Excel;
using System;
using System.Collections.Generic;
using System.Text;

namespace WindForecastAllocationSolution
{
    public class ExcelParser
    {
        public static void ReadInputFile(string filePath, out List<WindFarm> windFarms, out List<ZonalForecast> zonalForecasts, out GeographicalForecast geographicalForecast)
        {
           windFarms = new List<WindFarm>();
           zonalForecasts = new List<ZonalForecast>();
           geographicalForecast = new GeographicalForecast();         

            using (XLWorkbook workbook = new XLWorkbook(filePath))
            {
                try
                {
                    // Sheet 1 - Read Wind_Farms sheet
                    var windfarmSheet = workbook.Worksheet("Wind_Farms");
                    int farmLastRow = windfarmSheet.LastRowUsed().RowNumber();

                    for (int row = 2; row <= farmLastRow; row++)
                    {
                        WindFarm farm = new WindFarm
                        {
                            Farm_ID = windfarmSheet.Cell(row, 1).GetString(),
                            Zone = windfarmSheet.Cell(row, 2).GetString(),
                            Capacity_MW = ReadNullableDouble(windfarmSheet.Cell(row, 3)),
                            Forecast_MW = ReadNullableDouble(windfarmSheet.Cell(row, 4))
                        };
                        windFarms.Add(farm);
                    }

                    // Sheet 2 - Read Zonal_Forecast sheet
                    var zoneSheet = workbook.Worksheet("Zonal_Forecast");
                    int zoneLastRow = zoneSheet.LastRowUsed().RowNumber();
                    for (int row = 2; row <= zoneLastRow; row++)
                    {
                        ZonalForecast zone = new ZonalForecast
                        {
                            Zone = zoneSheet.Cell(row, 1).GetString(),
                            Zonal_Forecast_MW = ReadNullableDouble(zoneSheet.Cell(row, 2))
                        };
                        zonalForecasts.Add(zone);
                    }

                    // Sheet 2 - Read Total_Forecast sheet
                    var totalSheet = workbook.Worksheet("Total_Forecast");
                    geographicalForecast.Total_Forecast_MW = ReadNullableDouble(totalSheet.Cell(2, 2));
                }
                catch (Exception)
                {
                    // Errors found while reading the CSV file
                }
            }
        }
        private static double? ReadNullableDouble(IXLCell cell)
        {
            if (cell.IsEmpty())
            {
                return null;
            }

            if (cell.TryGetValue<double>(out double value))
            {
                return value;
            }

            return null;
        }
        public static void WriteOutputFile(List<WindFarm> windFarms, List<ZonalForecast> zoneForecasts, double geographicalForecast, double farmWeight, double zonalWeight,
                                           string outputFilePath)
        {
            // Create a new Excel workbook
            using var workbook = new XLWorkbook();

            // Sheet 1 - Optimized Forecast
            var worksheet = workbook.Worksheets.Add("Optimized_Forecast");

            // Write column headers
            worksheet.Cell(1, 1).Value = "Farm_ID";
            worksheet.Cell(1, 2).Value = "Zone";
            worksheet.Cell(1, 3).Value = "Capacity_MW";
            worksheet.Cell(1, 4).Value = "Original_Forecast_MW";
            worksheet.Cell(1, 5).Value = "Optimized_Forecast_MW";
            worksheet.Cell(1, 6).Value = "Adjustment_MW";

            int row = 2;

            foreach (var farm in windFarms)
            {
                worksheet.Cell(row, 1).Value = farm.Farm_ID;
                worksheet.Cell(row, 2).Value = farm.Zone;
                worksheet.Cell(row, 3).Value = farm.Capacity_MW.Value;
                worksheet.Cell(row, 4).Value = farm.Forecast_MW.Value;
                worksheet.Cell(row, 5).Value = farm.FinalForecast_MW;
                worksheet.Cell(row, 6).Value = farm.FinalForecast_MW - farm.Forecast_MW.Value;
                row++;
            }

            worksheet.Row(1).Style.Font.Bold = true;
            worksheet.Columns().AdjustToContents();

            // Sheet 2 - Optimization Validation
            var validationSheet = workbook.Worksheets.Add("Optimization_Validation");

            AddValidationSummary(validationSheet, windFarms, zoneForecasts, geographicalForecast, farmWeight, zonalWeight);

            // Save the output workbook
            workbook.SaveAs(outputFilePath);
        }
        private static void AddValidationSummary(IXLWorksheet sheet, List<WindFarm> farms, List<ZonalForecast> zoneForecasts, double geographicalForecast, double farmWeight, double zonalWeight)
        {
            int row = 1;
            double tolerance = 1e-6;

            // Overall Summary
            sheet.Cell(row, 1).Value = "OPTIMIZATION VALIDATION SUMMARY";
            row += 2;

            double originalFarmTotal = farms.Sum(f => f.Forecast_MW.Value);
            double optimizedFarmTotal = farms.Sum(f => f.FinalForecast_MW.Value);
            double totalCapacity = farms.Sum(f => f.Capacity_MW.Value);

            sheet.Cell(row, 1).Value = "Number of Wind Farms";
            sheet.Cell(row++, 2).Value = farms.Count;

            sheet.Cell(row, 1).Value = "Original Farm Forecast Total (MW)";
            sheet.Cell(row++, 2).Value = originalFarmTotal;

            sheet.Cell(row, 1).Value = "Geographical Forecast (MW)";
            sheet.Cell(row++, 2).Value = geographicalForecast;

            sheet.Cell(row, 1).Value = "Optimized Farm Forecast Total (MW)";
            sheet.Cell(row++, 2).Value = optimizedFarmTotal;

            sheet.Cell(row, 1).Value = "Total Installed Capacity (MW)";
            sheet.Cell(row++, 2).Value = totalCapacity;

            sheet.Cell(row, 1).Value = "Farm Weight";
            sheet.Cell(row++, 2).Value = farmWeight;

            sheet.Cell(row, 1).Value = "Zonal Weight";
            sheet.Cell(row++, 2).Value = zonalWeight;

            row++;

            // Validation Checks
            sheet.Cell(row, 1).Value = "VALIDATION CHECK";
            sheet.Cell(row, 2).Value = "STATUS";
            sheet.Cell(row, 3).Value = "DETAILS";
            row++;

            // 1. Geographical reconciliation
            bool geographicalCheck =
                Math.Abs(optimizedFarmTotal - geographicalForecast) <= tolerance;

            AddCheck(sheet, ref row, "Geographical Forecast Reconciliation", geographicalCheck, $"Difference: {optimizedFarmTotal - geographicalForecast:F8} MW");
            // 2. Farm capacity constraints
            bool capacityCheck = farms.All(f =>
                f.FinalForecast_MW >= -tolerance &&
                f.FinalForecast_MW <= f.Capacity_MW.Value + tolerance);

            AddCheck(sheet, ref row, "Farm Capacity Constraints", capacityCheck, "All optimized forecasts are within farm capacity limits.");

            // 3. Non-negative forecasts
            bool nonNegativeCheck =
                farms.All(f => f.FinalForecast_MW >= -tolerance);

            AddCheck(sheet, ref row, "Non-Negative Forecasts", nonNegativeCheck, "All optimized forecasts are non-negative.");

            // 4. Finite forecasts
            bool finiteCheck = farms.All(f => double.IsFinite(f.FinalForecast_MW.Value));

            AddCheck(sheet, ref row, "Finite Optimized Forecasts", finiteCheck, "No NaN or Infinity values in optimized forecasts.");

            // 5. Zero forecast farms adjusted
            int zeroForecastAdjusted = farms.Count(f => f.Forecast_MW.Value == 0 && f.FinalForecast_MW > tolerance);

            sheet.Cell(row, 1).Value = "Zero-Forecast Farms Adjusted";
            sheet.Cell(row++, 2).Value = zeroForecastAdjusted;

            // 6. Farms at maximum capacity
            int farmsAtCapacity = farms.Count(f =>
                Math.Abs(f.FinalForecast_MW.Value - f.Capacity_MW.Value) <= tolerance);

            sheet.Cell(row, 1).Value = "Farms at Maximum Capacity";
            sheet.Cell(row++, 2).Value = farmsAtCapacity;

            // 7. Farms at zero generation
            int farmsAtZero = farms.Count(f => Math.Abs(f.FinalForecast_MW.Value) <= tolerance);
            sheet.Cell(row, 1).Value = "Farms at Zero Generation";
            sheet.Cell(row++, 2).Value = farmsAtZero;
           
            row += 2;

            // Zonal Forecast Comparison
            sheet.Cell(row, 1).Value = "ZONAL FORECAST COMPARISON";
            row++;

            sheet.Cell(row, 1).Value = "Zone";
            sheet.Cell(row, 2).Value = "Original Zonal Forecast (MW)";
            sheet.Cell(row, 3).Value = "Optimized Farm Total (MW)";
            sheet.Cell(row, 4).Value = "Difference (MW)";
            row++;

            foreach (var zone in zoneForecasts)
            {
                double optimizedZoneTotal = farms.Where(f => f.Zone == zone.Zone).Sum(f => f.FinalForecast_MW.Value);

                double difference = optimizedZoneTotal - zone.Zonal_Forecast_MW.Value;

                sheet.Cell(row, 1).Value = zone.Zone;
                sheet.Cell(row, 2).Value = zone.Zonal_Forecast_MW.Value;
                sheet.Cell(row, 3).Value = optimizedZoneTotal;
                sheet.Cell(row, 4).Value = difference;

                row++;
            }

            // Formatting
            sheet.Range("A1:D1").Style.Font.Bold = true;
            sheet.Columns().AdjustToContents();
            sheet.SheetView.FreezeRows(1);
        }
        private static void AddCheck(IXLWorksheet sheet, ref int row, string checkName, bool passed, string details)
        {
            sheet.Cell(row, 1).Value = checkName;
            sheet.Cell(row, 2).Value = passed ? "PASS" : "FAIL";
            sheet.Cell(row, 3).Value = details;

            row++;
        }
    }
}
