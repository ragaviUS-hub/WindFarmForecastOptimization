using DocumentFormat.OpenXml.Bibliography;
using DocumentFormat.OpenXml.Drawing.Charts;
using DocumentFormat.OpenXml.InkML;
using System;
using System.Collections.Generic;
using System.Text;
using WindForecastAllocationSolution;

namespace WindForecastAllocationSolution
{
    public class WindForecastOptimization
    { 
        private const double Tolerance = 1e-8;
        public static void GenerateOptimalForecast(List<WindFarm> farms, List<ZonalForecast> zoneForecasts, GeographicalForecast geographicalForecastModel,
                                            double farmWeight, double zonalWeight)
        {
            if (farmWeight <= 0 || zonalWeight <= 0)
            {
                throw new ArgumentException("Weights must be positive.");
            }

            //Data Validation and Logging
            ValidateInputs(farms, zoneForecasts, geographicalForecastModel);
            double geographicalForecast = geographicalForecastModel.Total_Forecast_MW.Value;

            // Convert zonal forecasts into a dictionary.
            var zoneMap = zoneForecasts.ToDictionary(z => z.Zone, z => z.Zonal_Forecast_MW.Value);

            // Group farms zone-wise.
            var farmsByZone = farms.GroupBy(f => f.Zone).ToList();

            #region Find suitable lower and upper bounds for the Lagrange multiplier(Lambda)
            double low = -1;
            double high = 1;
            int maxAttempts = 100; int attempts = 0;

            while (CalculateTotal(farmsByZone, zoneMap, low, farmWeight, zonalWeight) < geographicalForecast) 
            {
                // Find the lower bound for lambda.
                // The total generation should be greater than or equal to the geographical forecast.
                // Decrease lambda until this condition is satisfied.
                low *= 2;
                attempts++;

                if (attempts >= maxAttempts)
                {
                    throw new InvalidOperationException("Unable to find a suitable lower lambda bound.");
                }
            }

            attempts = 0;
            while (CalculateTotal(farmsByZone, zoneMap, high, farmWeight, zonalWeight) > geographicalForecast)
            {
                // Find the upper bound for lambda.
                // The total generation should be less than or equal to the geographical forecast.
                // Increase lambda until this condition is satisfied.
                high *= 2;
                attempts++;

                if (attempts >= maxAttempts)
                {
                    throw new InvalidOperationException("Unable to find a suitable upper lambda bound.");
                }
            }
            #endregion

            #region Find the optimal Lambda value from the selected Lambda upper and lower bounds
            double finalLambda = 0.0;

            for (int iteration = 0; iteration < 200; iteration++)
            {
                double mid = (low + high) / 2;

                double total = CalculateTotal(farmsByZone, zoneMap, mid, farmWeight, zonalWeight);

                if (Math.Abs(total - geographicalForecast) < Tolerance)
                {
                    finalLambda = mid;
                    break;
                }

                if (total > geographicalForecast)
                {
                    //To reduce calaculated geographical Forecast => Increase lamda
                    low = mid;
                }
                else
                {
                    //To increase calaculated geographical Forecast => decrease lamda 
                    high = mid;
                }

                finalLambda = (low + high) / 2; // when the tolerance limit is not met, gets executed (not converging)
            }

            #endregion

            #region Calculate Final Farm Forecasts

            CalculateTotal(farmsByZone, zoneMap, finalLambda, farmWeight, zonalWeight, updateFarmValues: true);

            // Final validation.
            double finalTotal = farms.Sum(f => f.FinalForecast_MW.Value);

            if (Math.Abs(finalTotal - geographicalForecast) > 1e-6)
            {
                throw new Exception($"Geographical total mismatch. Expected: " + $"{geographicalForecast}, Actual: {finalTotal}");
            }
            #endregion

        }
        private static double CalculateTotal(IEnumerable<IGrouping<string, WindFarm>> farmsByZone, Dictionary<string, double> zoneMap, double lambda,
                                        double farmWeight, double zonalWeight, bool updateFarmValues = false)
        {
            double total = 0;

            //Loop through each zone  
            foreach (var zoneGroup in farmsByZone) 
            {
                string zone = zoneGroup.Key;

                double zonalForecast = zoneMap[zone];

                var farms = zoneGroup.ToList();

                //Find the optimum "zoneTotal" for the respective "lambda"
                double zoneTotal = CalculateZoneTotal(farms, zonalForecast, lambda, farmWeight, zonalWeight);

                //Loop through each farms  
                foreach (var farm in farms)
                {
                    double adjustment = (zonalWeight * (zoneTotal - zonalForecast) + lambda / 2) / farmWeight;

                    // using the found optimum "zoneTotal" for the respective "lambda", calculate individual farm forecasts in the zone.
                    double finalForecast = Math.Clamp(farm.Forecast_MW.Value - adjustment, 0, farm.Capacity_MW.Value);

                    if (updateFarmValues)
                    {
                        farm.FinalForecast_MW = finalForecast;
                    }

                    //Add the sumation of the individual farm forecasts
                    total += finalForecast; 
                }
            }

            return total; //GeographicalForecast_new(N+S+E+W)
        }
        private static double CalculateZoneTotal(List<WindFarm> farms, double zonalForecast, double lambda, double farmWeight, double zonalWeight)
        {
            double low = 0; // Zonal Level - Forecast minimum constraint  
            double high = farms.Sum(f => f.Capacity_MW.Value); //Zonal Level - Forecast maximum constraint

            // Inner bisection:
            // Find the total generation for this zone.

            for (int iteration = 0; iteration < 200; iteration++)
            {
                double mid = (low + high) / 2;

                double calculatedTotal = 0;

                foreach (var farm in farms)
                {
                    double adjustment = (zonalWeight * (mid - zonalForecast) + lambda / 2) / farmWeight;
                    //checks if the New forecast value (farm.Forecast_MW - adjustment) is within the farm's min and max constraint
                    double forecast = Math.Clamp(farm.Forecast_MW.Value - adjustment, 0, farm.Capacity_MW.Value); 
                    calculatedTotal += forecast;
                }

                double difference = calculatedTotal - mid;

                if (Math.Abs(difference) < Tolerance)
                {
                    return mid;
                }

                if (difference > 0) 
                {
                    //Calculated farm total is greater than assumed zonal total(mid).Assumed total(mid) is too low, so increase it.
                    low = mid;
                }
                else
                {
                    //Calculated farm total is lesser than assumed zonal total(mid).Assumed total(mid) is too high, so decrease it
                    high = mid;
                }
            }

            return (low + high) / 2; // when the tolerance limit is not met, gets executed (not converging)
        }
        
        private static void ValidateInputs(List<WindFarm> farms, List<ZonalForecast> zoneForecasts, GeographicalForecast geographicalForecastModel)
        {
            List<string> errors = new List<string>();

            if (farms == null || farms.Count == 0)
            {
                errors.Add("No farm forecasts provided.");
            }

            if (zoneForecasts == null || zoneForecasts.Count == 0)
            {
                errors.Add("No zonal forecasts provided.");
            }

            if (!geographicalForecastModel.Total_Forecast_MW.HasValue || !double.IsFinite(geographicalForecastModel.Total_Forecast_MW.Value) || geographicalForecastModel.Total_Forecast_MW.Value < 0)
            {
                errors.Add("Invalid or missing geographical forecast.");
            }

            // Continue only if the collections are available.
            if (farms != null && farms.Count > 0 && zoneForecasts != null && zoneForecasts.Count > 0)
            {
                var zoneNames = zoneForecasts
                    .Where(z => z != null && !string.IsNullOrWhiteSpace(z.Zone))
                    .Select(z => z.Zone)
                    .ToHashSet();

                // Validate individual farm records.
                foreach (var farm in farms)
                {
                    if (farm == null)
                    {
                        errors.Add("Farm record cannot be null.");
                        continue;
                    }

                    if (string.IsNullOrWhiteSpace(farm.Farm_ID))
                    {
                        errors.Add("Farm ID is missing.");
                    }

                    if (string.IsNullOrWhiteSpace(farm.Zone))
                    {
                        errors.Add($"Zone is missing for farm {farm.Farm_ID}.");
                    }

                    else if (!zoneNames.Contains(farm.Zone))
                    {
                        errors.Add($"Missing zonal forecast for zone {farm.Zone}.");
                    }

                    if (!farm.Capacity_MW.HasValue ||
                        !double.IsFinite(farm.Capacity_MW.Value) ||
                        farm.Capacity_MW.Value < 0)
                    {
                        errors.Add($"Invalid capacity for farm {farm.Farm_ID}.");
                    }

                    if (!farm.Forecast_MW.HasValue ||
                        !double.IsFinite(farm.Forecast_MW.Value) ||
                        farm.Forecast_MW.Value < 0)
                    {
                        errors.Add($"Invalid forecast for farm {farm.Farm_ID}.");
                    }

                    if (farm.Forecast_MW.HasValue &&
                        farm.Capacity_MW.HasValue &&
                        double.IsFinite(farm.Forecast_MW.Value) &&
                        double.IsFinite(farm.Capacity_MW.Value) &&
                        farm.Forecast_MW.Value > farm.Capacity_MW.Value)
                    {
                        errors.Add($"Forecast exceeds capacity for farm {farm.Farm_ID}.");
                    }
                }

                // Validate zonal forecast records.
                foreach (var zone in zoneForecasts)
                {
                    if (zone == null)
                    {
                        errors.Add("Zonal record cannot be null.");
                        continue;
                    }

                    if (string.IsNullOrWhiteSpace(zone.Zone))
                    {
                        errors.Add("Zone name is missing.");
                    }

                    if (!zone.Zonal_Forecast_MW.HasValue ||
                        !double.IsFinite(zone.Zonal_Forecast_MW.Value) ||
                        zone.Zonal_Forecast_MW.Value < 0)
                    {
                        errors.Add($"Invalid zonal forecast for {zone.Zone}.");
                    }

                    if (!string.IsNullOrWhiteSpace(zone.Zone) &&
                        !farms.Any(f => f != null && f.Zone == zone.Zone))
                    {
                        errors.Add($"No farms found for zone {zone.Zone}.");
                    }
                }

                // Validate geographical forecast against total capacity.
                if (geographicalForecastModel.Total_Forecast_MW.HasValue &&
                    double.IsFinite(geographicalForecastModel.Total_Forecast_MW.Value) &&
                    geographicalForecastModel.Total_Forecast_MW.Value >= 0 &&
                    farms.All(f => f != null &&
                                   f.Capacity_MW.HasValue &&
                                   double.IsFinite(f.Capacity_MW.Value) &&
                                   f.Capacity_MW.Value >= 0))
                {
                    double totalCapacity = farms.Sum(f => f.Capacity_MW.Value);

                    if (geographicalForecastModel.Total_Forecast_MW.Value > totalCapacity)
                        errors.Add("Geographical forecast exceeds total installed capacity.");
                }
            }

            // Throw all validation errors together.
            if (errors.Count > 0)
            {
                throw new ArgumentException(
                    "Input validation failed:\n- " + string.Join("\n- ", errors));
            }        
        }
    }
}
