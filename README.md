# WindFarmForecastOptimization
Wind farm forecasts calculated using Weighted least square approach.

#How to Run:

Prerequisites
- Visual Studio 2022 or .NET SDK (compatible with the project).
- ClosedXML NuGet package for Excel file handling.

Steps
1. Clone or download the GitHub repository.
2. Open the solution (.sln) in Visual Studio.
3. Restore the required NuGet packages.
4. Build the solution.
5. Run the application.

Input File
- Provide the path to the input Excel workbook when prompted.
- Ensure the workbook contains the required worksheets: Wind_Farms, Zonal_Forecast and Total_Forecast.

Output
- Provide the output folder path when prompted.
- The application generates an Excel file containing:
  - Optimized_Forecast: Optimized forecast for each wind farm.
  - Optimization_Validation: Summary of optimization results and validation checks.
