using FluentResults;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using PocketAdvisor.Enums;
using PocketAdvisor.Responses.ExchangeRates;
using PocketAdvisor.Services.Interfaces;

namespace PocketAdvisor.WebApplication.Controllers;

/// <summary>
/// The controller responsible for handling exchange rate-related operations.
/// </summary>
[Authorize]
[Route("api/exchange-rates")]
[ProducesResponseType(typeof(void), StatusCodes.Status401Unauthorized)]
public sealed class ExchangeRateController
    : BaseController<IExchangeRateService>
{
    #region Constructors

    /// <summary>
    /// Initializes a new instance of the <see cref="ExchangeRateController" /> class.
    /// </summary>
    /// <param name="exchangeRateService">The exchange rate service instance.</param>
    public ExchangeRateController(IExchangeRateService exchangeRateService) : base(exchangeRateService) { }

    #endregion

    #region GetExchangeRateAsync

    /// <summary>
    /// Suggests the exchange rate between two currencies for the specified date asynchronously.
    /// </summary>
    /// <param name="from">The ISO 4217 numeric code of the currency the amount is converted from.</param>
    /// <param name="to">The ISO 4217 numeric code of the currency the amount is converted to.</param>
    /// <param name="date">The date for which the rate is needed (yyyy-MM-dd).</param>
    [HttpGet]
    [ProducesResponseType(typeof(ExchangeRateResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(void), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetExchangeRateAsync([FromQuery, BindRequired] ECurrencyCode from,
        [FromQuery, BindRequired] ECurrencyCode to, [FromQuery, BindRequired] DateOnly date)
    {
        Result<ExchangeRateResponse> result = await Service.GetExchangeRateAsync(from, to, date);

        if (result.IsFailed)
        {
            return NotFound();
        }

        return Ok(result.Value);
    }

    #endregion
}
