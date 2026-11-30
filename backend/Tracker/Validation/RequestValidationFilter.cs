using FluentValidation;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Tracker.Validation;

public sealed class RequestValidationFilter : IAsyncActionFilter
{
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        foreach (var arg in context.ActionArguments.Values)
        {
            if (arg is null) continue;
            
            var validatorType = typeof(IValidator<>).MakeGenericType(arg.GetType());

            if (context.HttpContext.RequestServices.GetService(validatorType) is not IValidator validator) continue;
            
            var validationContext = new ValidationContext<object>(arg);
            
            var result = await validator.ValidateAsync(validationContext, context.HttpContext.RequestAborted);
            
            result.Errors.ForEach(x => context.ModelState.AddModelError(x.PropertyName, x.ErrorMessage));
        }

        if (!context.ModelState.IsValid)
        {
            var problem = new ValidationProblemDetails(context.ModelState)
            {
                Status = StatusCodes.Status400BadRequest,
                Extensions =
                {
                    ["code"] = "invalid_request"
                }
            };
            
            context.Result = new BadRequestObjectResult(problem);
            return;
        }
        
        await next();
    }
}