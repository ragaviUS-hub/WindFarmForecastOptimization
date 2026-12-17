using System;
using System.Collections.Generic;
using System.Text;

namespace WindForecastAllocationSolution
{
    public class WindFarm
    {
        public string Farm_ID { get; set; }

        public string Zone { get; set; }

        public double? Capacity_MW { get; set; }

        public double? Forecast_MW { get; set; }
        public double? FinalForecast_MW { get; set; }
    }
    public class ZonalForecast
    {
        public string Zone { get; set; }

        public double? Zonal_Forecast_MW { get; set; }
    }
    public class GeographicalForecast
    {
        public double? Total_Forecast_MW { get; set; }
    }
}
