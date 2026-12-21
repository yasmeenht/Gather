namespace MasterpieceMVC.Services.Email;

/// <summary>Called by the host instead of the old development/unconfigured sender selection.</summary>
public static class GatherSecurity
{
    public static IServiceCollection AddGatherSecurity(this IServiceCollection services,
        IConfiguration configuration, IHostEnvironment environment)
    {
        var links = new PublicLinks(configuration, environment);
        services.AddSingleton(links);
        if (environment.IsDevelopment())
        {
            // Development captures mail unless the developer explicitly opts in to secure delivery.
            if (configuration.GetValue<bool>("Smtp:Enabled"))
                services.AddSingleton<IEmailSender>(new SmtpEmailSender(configuration));
            else
                services.AddSingleton<IEmailSender, FileEmailSender>();
            services.AddHostedService<DevelopmentMailCleanup>();
            return services;
        }

        // Validate before accepting traffic. Never fall back to capturing real mail on disk.
        services.AddSingleton<IEmailSender>(new SmtpEmailSender(configuration));
        services.AddHttpsRedirection(options => options.HttpsPort = links.Origin.Port);
        services.ConfigureApplicationCookie(options =>
        {
            options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
            options.Cookie.HttpOnly = true;
            options.Cookie.SameSite = SameSiteMode.Lax;
        });
        services.AddAntiforgery(options => options.Cookie.SecurePolicy = CookieSecurePolicy.Always);
        return services;
    }

    // Call inside the non-Development branch before static files and authentication.
    public static void UseGatherTransport(this IApplicationBuilder app)
    {
        var origin = app.ApplicationServices.GetRequiredService<PublicLinks>().Origin;
        app.Use(async (context, next) =>
        {
            var request = context.Request;
            if (!string.Equals(request.Host.Host, origin.Host, StringComparison.OrdinalIgnoreCase) ||
                (!request.IsHttps && !HttpMethods.IsGet(request.Method) && !HttpMethods.IsHead(request.Method)))
            {
                context.Response.StatusCode = StatusCodes.Status400BadRequest;
                return;
            }
            await next();
        });
        app.UseHttpsRedirection();
    }
}
