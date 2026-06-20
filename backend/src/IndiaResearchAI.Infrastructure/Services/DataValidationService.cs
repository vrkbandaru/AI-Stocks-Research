using IndiaResearchAI.Core.Interfaces;
using IndiaResearchAI.Core.Models;
using Microsoft.Extensions.Logging;

namespace IndiaResearchAI.Infrastructure.Services
{
    /// <summary>
    /// Service implementation of IDataValidationService.
    /// The DataValidationAgent wraps this for the agent pipeline.
    /// </summary>
    public class DataValidationService : IDataValidationService
    {
        private readonly IDataIngestionService        _ingestion;
        private readonly ILogger<DataValidationService> _logger;

        public DataValidationService(
            IDataIngestionService ingestion,
            ILogger<DataValidationService> logger)
        {
            _ingestion = ingestion;
            _logger    = logger;
        }

        public async Task<ValidationResult> ValidateAsync(string ticker, CancellationToken ct = default)
        {
            var result   = new ValidationResult { Ticker = ticker, ValidatedAt = DateTime.UtcNow };
            var errors   = new List<string>();
            var warnings = new List<string>();
            int score    = 100;

            var stock = await _ingestion.GetStockAsync(ticker, ct);
            if (stock == null)
            {
                result.Errors  = new List<string> { $"'{ticker}' not found on NSE or BSE" };
                result.IsValid = false;
                return result;
            }

            if (stock.CurrentPrice <= 0)
            {
                errors.Add("Price is zero — market may be closed or ticker invalid");
                score -= 30;
            }

            if (stock.LastUpdated < DateTime.UtcNow.AddHours(-6))
            {
                warnings.Add("Price data older than 6 hours");
                score -= 10;
            }

            var financials = await _ingestion.GetFinancialsAsync(ticker, ct);
            if (financials == null)
            {
                errors.Add("Financial statements unavailable from Yahoo Finance");
                score -= 30;
            }
            else if (financials.Revenue <= 0)
            {
                warnings.Add("Revenue data is zero — company may be pre-revenue");
                score -= 10;
            }

            var technicals = await _ingestion.GetTechnicalsAsync(ticker, ct);
            if (technicals == null)
            {
                warnings.Add("Insufficient price history for technical indicators");
                score -= 15;
            }

            result.IsValid          = errors.Count == 0;
            result.DataQualityScore = Math.Max(0, score);
            result.Errors           = errors;
            result.Warnings         = warnings;

            _logger.LogInformation(
                "Validation {Ticker}: Valid={Valid}, Score={Score}",
                ticker, result.IsValid, result.DataQualityScore);

            return result;
        }
    }
}
