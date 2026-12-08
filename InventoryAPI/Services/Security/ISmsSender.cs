namespace InventoryAPI.Services.Security;
public interface ISmsSender { Task SendPasswordResetCodeAsync(string phoneNumber, string code); }
public class ConsoleSmsSender : ISmsSender
{
    private readonly ILogger<ConsoleSmsSender> _logger;
    public ConsoleSmsSender(ILogger<ConsoleSmsSender> logger) => _logger = logger;
    public Task SendPasswordResetCodeAsync(string phoneNumber, string code)
    {
        _logger.LogWarning("DEV SMS OTP for {Phone}: {Code}. Replace ConsoleSmsSender with Twilio/Unifonic provider in production.", phoneNumber, code);
        return Task.CompletedTask;
    }
}
