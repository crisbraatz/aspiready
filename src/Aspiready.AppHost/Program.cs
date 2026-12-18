using System.Globalization;

using Aspire.Hosting.Docker;
using Aspire.Hosting.Docker.Resources.ComposeNodes;
using Aspire.Hosting.Docker.Resources.ServiceNodes;
using Aspire.Hosting.Dotnet;
using Aspire.Hosting.JavaScript;

using Aspiready.AppHost;

IDistributedApplicationBuilder builder = DistributedApplication.CreateBuilder(args);

const string postgresImageTag = "19.0";
const string rabbitMqImageTag = "4.4.2-management";
const string valkeyImageTag = "9.2.2";
const string mailPitImageTag = "v1.35.1";
const string rustFsImageTag = "1.0.7";
const string caddyImageTag = "2.11.9";
const string dashboardImageRegistry = "mcr.microsoft.com";
const string dashboardImage = "aspire/dashboard";
const string dashboardImageTag = "17.0.1";
const int webDevPort = 4200;
const int localHttpsPort = 443;
const int postgresHostPort = 5432;
const int valkeyHostPort = 6379;
const int rabbitMqAmqpHostPort = 5672;
const int rabbitMqManagementHostPort = 15672;
const int rustFsS3HostPort = 9000;
const int rustFsConsoleHostPort = 9001;
const int mailPitSmtpHostPort = 1025;
const int mailPitHttpHostPort = 8025;
const int apiHostPort = 5080;
const string localPublicUrl = "https://localhost";
const string localPasskeyDomain = "localhost";
const string localSmtpFromAddress = "no-reply@aspiready.localhost";
const string localSupportEmail = "support@aspiready.localhost";
const string localSupportUrl = "https://localhost/support";
const string composeRestartPolicy = "unless-stopped";
const string composeNoRestartPolicy = "no";
const string backupServiceName = "backup";
const string bootstrapServiceName = "bootstrap";
const string postgresServiceName = "postgres";
const string rabbitMqServiceName = "rabbitmq";
const string rustFsServiceName = "rustfs";
const string composeServiceHealthy = "service_healthy";
const string composeDashboardServiceName = "compose-dashboard";
const string aspNetCoreForwardedHeadersKey = "ASPNETCORE_FORWARDEDHEADERS_ENABLED";
const string composeNetworkName = "aspire";
const string composeNetworkSubnet = "172.30.0.0/24";
const string composeDashboardUpstream = "compose-dashboard:18888";
const string mailPitUiUsername = "aspiready";
const string localDashboardUpstream = "https://host.containers.internal:17025";

IResourceBuilder<ParameterResource> installerEmail = builder.AddParameter("installer-email", secret: builder.ExecutionContext.IsPublishMode);

IResourceBuilder<ParameterResource> installerLanguage = builder.AddParameter("installer-language", "en", publishValueAsDefault: true);

IResourceBuilder<ParameterResource> storageBucket = builder.AddParameter("storage-bucket", "aspiready", publishValueAsDefault: true);

IResourceBuilder<ParameterResource> organizationsAllowMultiple = builder.AddParameter(
    "organizations-allow-multiple",
    builder.ExecutionContext.IsPublishMode ? "false" : "true",
    publishValueAsDefault: true);

IResourceBuilder<ParameterResource> rustFsAccessKey = builder.AddParameter(
    "rustfs-access-key",
    new GenerateParameterDefault { MinLength = 20, Special = false, MinUpper = 2, MinLower = 2, MinNumeric = 2 },
    secret: true,
    persist: true);

IResourceBuilder<ParameterResource> rustFsSecretKey = builder.AddParameter(
    "rustfs-secret-key",
    new GenerateParameterDefault { MinLength = 40, Special = false, MinUpper = 2, MinLower = 2, MinNumeric = 2 },
    secret: true,
    persist: true);

IResourceBuilder<ParameterResource> dashboardBrowserToken = builder.AddParameter(
    "dashboard-browser-token",
    new GenerateParameterDefault { MinLength = 32, Special = false },
    secret: true,
    persist: true);

IResourceBuilder<ParameterResource> dashboardOtlpApiKey = builder.AddParameter(
    "dashboard-otlp-api-key",
    new GenerateParameterDefault { MinLength = 32, Special = false },
    secret: true,
    persist: true);

IResourceBuilder<ParameterResource> dataProtectionKey = builder.AddParameter(
    "data-protection-key",
    new Base64KeyParameterDefault(32),
    secret: true,
    persist: true);

IResourceBuilder<DockerComposeEnvironmentResource> compose = builder.AddDockerComposeEnvironment("compose")
    .WithDashboard(dashboard => dashboard
        .WithImageRegistry(dashboardImageRegistry)
        .WithImage(dashboardImage)
        .WithImageTag(dashboardImageTag)
        .WithForwardedHeaders(true)
        .WithEnvironment("Dashboard__Frontend__AuthMode", "BrowserToken")
        .WithEnvironment("Dashboard__Frontend__BrowserToken", dashboardBrowserToken)
        .WithEnvironment("Dashboard__Otlp__AuthMode", "ApiKey")
        .WithEnvironment("Dashboard__Otlp__PrimaryApiKey", dashboardOtlpApiKey));

_ = compose.ConfigureComposeFile(composeFile =>
{
    foreach (Service service in composeFile.Services.Values)
    {
        service.Restart = composeRestartPolicy;
        _ = service.Environment.Remove(aspNetCoreForwardedHeadersKey);
    }

    if (composeFile.Services.TryGetValue(postgresServiceName, out Service? postgresService))
    {
        postgresService.Healthcheck = CreateComposeHealthcheck("pg_isready --host 127.0.0.1 --username postgres");
    }

    if (composeFile.Services.TryGetValue(rabbitMqServiceName, out Service? rabbitMqService))
    {
        rabbitMqService.Healthcheck = CreateComposeHealthcheck("rabbitmq-diagnostics --quiet ping");
    }

    if (composeFile.Services.TryGetValue(rustFsServiceName, out Service? rustFsService))
    {
        rustFsService.Healthcheck = CreateComposeHealthcheck("curl --fail --silent http://127.0.0.1:9000/health");
    }

    if (composeFile.Services.TryGetValue(bootstrapServiceName, out Service? bootstrapService))
    {
        bootstrapService.Restart = composeNoRestartPolicy;

        foreach (string dependency in new[] { postgresServiceName, rabbitMqServiceName, rustFsServiceName })
        {
            bootstrapService.DependsOn[dependency] = new ServiceDependency { Condition = composeServiceHealthy };
        }
    }

    if (composeFile.Services.TryGetValue(backupServiceName, out Service? backupService))
    {
        backupService.DependsOn[postgresServiceName] = new ServiceDependency { Condition = composeServiceHealthy };
        backupService.DependsOn[rustFsServiceName] = new ServiceDependency { Condition = composeServiceHealthy };
        backupService.Healthcheck = new Healthcheck
        {
            Test = ["CMD", "/usr/local/bin/aspiready-backup", "health"],
            Interval = "30s",
            Timeout = "10s",
            Retries = 3,
            StartPeriod = "15s",
        };
    }

    if (composeFile.Services.TryGetValue(composeDashboardServiceName, out Service? dashboardService))
    {
        dashboardService.Ports.Clear();
    }

    if (composeFile.Networks.TryGetValue(composeNetworkName, out Network? network))
    {
        network.Ipam = new Ipam
        {
            Driver = "default",
            Config = [new Dictionary<string, string>(StringComparer.Ordinal) { ["subnet"] = composeNetworkSubnet }],
        };
    }
});

IResourceBuilder<PostgresServerResource> postgres = builder.AddPostgres("postgres", port: postgresHostPort)
    .WithImageTag(postgresImageTag)
    .WithArgs("-c", $"max_connections={PostgresConnectionLimit.MaxConnections}")
    .WithDataVolume();

IResourceBuilder<PostgresDatabaseResource> platformDatabase = postgres.AddDatabase("platform");

IResourceBuilder<RabbitMQServerResource> rabbitMq = builder.AddRabbitMQ("rabbitmq", port: rabbitMqAmqpHostPort)
    .WithManagementPlugin(port: rabbitMqManagementHostPort)
    .WithImageTag(rabbitMqImageTag)
    .WithDataVolume();

IResourceBuilder<ValkeyResource> valkey = builder.AddValkey("valkey", port: valkeyHostPort)
    .WithImageTag(valkeyImageTag)
    .WithDataVolume();

IResourceBuilder<ContainerResource> rustFs = builder.AddContainer(rustFsServiceName, "rustfs/rustfs", rustFsImageTag)
    .WithHttpEndpoint(port: rustFsS3HostPort, targetPort: 9000, name: "s3")
    .WithHttpEndpoint(port: rustFsConsoleHostPort, targetPort: 9001, name: "console")
    .WithEnvironment("RUSTFS_ACCESS_KEY", rustFsAccessKey)
    .WithEnvironment("RUSTFS_SECRET_KEY", rustFsSecretKey)
    .WithVolume("rustfs-data", "/data")
    .WithHttpHealthCheck("/health", endpointName: "s3");

IResourceBuilder<DotnetProjectResource> bootstrap = builder.AddDotnetProject(bootstrapServiceName, "../Aspiready.Worker/Aspiready.Worker.csproj")
    .WithArgs("bootstrap")
    .WithReference(postgres)
    .WithReference(platformDatabase)
    .WithReference(rabbitMq)
    .WithEnvironment("Bootstrap__InstallerEmail", installerEmail)
    .WithEnvironment("Bootstrap__InstallerLanguage", installerLanguage)
    .WaitFor(postgres)
    .WaitFor(platformDatabase)
    .WaitFor(rabbitMq)
    .WaitFor(rustFs);

IResourceBuilder<DotnetProjectResource> api = builder.AddDotnetProject("api", "../Aspiready.Api/Aspiready.Api.csproj")
    .WithReference(postgres)
    .WithReference(platformDatabase)
    .WithReference(rabbitMq)
    .WithReference(valkey)
    .WithEndpoint("http", endpoint => endpoint.Port = apiHostPort)
    .WithEnvironment("DataProtection__KeyEncryptionKey", dataProtectionKey)
    .WaitFor(platformDatabase)
    .WaitFor(rabbitMq)
    .WaitFor(valkey)
    .WaitFor(rustFs)
    .WaitForCompletion(bootstrap)
    .WithHttpHealthCheck("/health/ready");

IResourceBuilder<DotnetProjectResource> worker = builder.AddDotnetProject("worker", "../Aspiready.Worker/Aspiready.Worker.csproj")
    .WithReference(postgres)
    .WithReference(platformDatabase)
    .WithReference(rabbitMq)
    .WithReference(valkey)
    .WaitFor(platformDatabase)
    .WaitFor(rabbitMq)
    .WaitFor(valkey)
    .WaitFor(rustFs)
    .WaitForCompletion(bootstrap)
    .PublishAsDockerComposeService((_, service) => service.Healthcheck = new Healthcheck
    {
        Test = ["CMD", "/app/Aspiready.Worker", "health"],
        Interval = "30s",
        Timeout = "10s",
        Retries = 3,
        StartPeriod = "30s",
    });

foreach (IResourceBuilder<DotnetProjectResource> stored in new[] { bootstrap, api, worker })
{
    _ = stored
        .WithEnvironment("Storage__ServiceUrl", rustFs.GetEndpoint("s3"))
        .WithEnvironment("Storage__AccessKey", rustFsAccessKey)
        .WithEnvironment("Storage__SecretKey", rustFsSecretKey)
        .WithEnvironment("Storage__Bucket", storageBucket)
        .WithEnvironment("Organizations__AllowMultiple", organizationsAllowMultiple);
}

if (builder.ExecutionContext.IsPublishMode)
{
    ReferenceExpression otlpApiKeyHeader = ReferenceExpression.Create($"x-otlp-api-key={dashboardOtlpApiKey}");

    IResourceBuilder<ParameterResource> environmentName = builder.AddParameter("environment");
    IResourceBuilder<ParameterResource> siteAddress = builder.AddParameter("site-address");
    IResourceBuilder<ParameterResource> dashboardAddress = builder.AddParameter("dashboard-address");
    IResourceBuilder<ParameterResource> acmeEmail = builder.AddParameter("acme-email");
    IResourceBuilder<ParameterResource> apiReferenceEnabled = builder.AddParameter("api-reference-enabled");
    IResourceBuilder<ParameterResource> dataProtectionPreviousKeys = builder.AddParameter("data-protection-previous-keys", secret: true);

    IResourceBuilder<ParameterResource> localizationMode = builder.AddParameter("localization-mode", "multi", publishValueAsDefault: true);
    IResourceBuilder<ParameterResource> localizationLanguage = builder.AddParameter("localization-language", "en", publishValueAsDefault: true);
    IResourceBuilder<ParameterResource> smtpHost = builder.AddParameter("smtp-host");
    IResourceBuilder<ParameterResource> smtpPort = builder.AddParameter("smtp-port", "587", publishValueAsDefault: true);
    IResourceBuilder<ParameterResource> smtpSecureSocketOptions = builder.AddParameter("smtp-secure-socket-options", "StartTls", publishValueAsDefault: true);
    IResourceBuilder<ParameterResource> smtpUserName = builder.AddParameter("smtp-username", string.Empty, publishValueAsDefault: true);
    IResourceBuilder<ParameterResource> smtpPassword = builder.AddParameter("smtp-password", secret: true);
    IResourceBuilder<ParameterResource> smtpFromAddress = builder.AddParameter("smtp-from-address");
    IResourceBuilder<ParameterResource> smtpFromName = builder.AddParameter("smtp-from-name", "aspiready", publishValueAsDefault: true);
    IResourceBuilder<ParameterResource> supportEmail = builder.AddParameter("support-email", string.Empty, publishValueAsDefault: true);
    IResourceBuilder<ParameterResource> supportUrl = builder.AddParameter("support-url", string.Empty, publishValueAsDefault: true);
    IResourceBuilder<ParameterResource> backupRepository = builder.AddParameter("backup-repository", string.Empty, publishValueAsDefault: true);
    IResourceBuilder<ParameterResource> backupEncryptionPassword = builder.AddParameter("backup-encryption-password", secret: true);
    IResourceBuilder<ParameterResource> backupS3AccessKey = builder.AddParameter("backup-s3-access-key", secret: true);
    IResourceBuilder<ParameterResource> backupS3SecretKey = builder.AddParameter("backup-s3-secret-key", secret: true);
    IResourceBuilder<ParameterResource> backupS3Region = builder.AddParameter("backup-s3-region", "us-east-1", publishValueAsDefault: true);
    IResourceBuilder<ParameterResource> backupSchedule = builder.AddParameter("backup-schedule", "0 3 * * *", publishValueAsDefault: true);
    IResourceBuilder<ParameterResource> backupCheckSchedule = builder.AddParameter("backup-check-schedule", "0 4 * * 0", publishValueAsDefault: true);
    IResourceBuilder<ParameterResource> backupKeepDaily = builder.AddParameter("backup-keep-daily", "14", publishValueAsDefault: true);
    IResourceBuilder<ParameterResource> backupKeepWeekly = builder.AddParameter("backup-keep-weekly", "8", publishValueAsDefault: true);
    IResourceBuilder<ParameterResource> backupKeepMonthly = builder.AddParameter("backup-keep-monthly", "6", publishValueAsDefault: true);
    IResourceBuilder<ParameterResource> backupHealthcheckUrl = builder.AddParameter("backup-healthcheck-url", string.Empty, publishValueAsDefault: true);

    ReferenceExpression publicUrl = ReferenceExpression.Create($"https://{siteAddress}");

    foreach (IResourceBuilder<DotnetProjectResource> mailSender in new[] { bootstrap, worker })
    {
        _ = mailSender
            .WithEnvironment("Smtp__Host", smtpHost)
            .WithEnvironment("Smtp__Port", smtpPort)
            .WithEnvironment("Smtp__SecureSocketOptions", smtpSecureSocketOptions)
            .WithEnvironment("Smtp__UserName", smtpUserName)
            .WithEnvironment("Smtp__Password", smtpPassword)
            .WithEnvironment("Smtp__FromAddress", smtpFromAddress)
            .WithEnvironment("Smtp__FromName", smtpFromName)
            .WithEnvironment("Site__PublicUrl", publicUrl);
    }

    foreach (IResourceBuilder<DotnetProjectResource> localized in new[] { api, bootstrap, worker })
    {
        _ = localized
            .WithEnvironment("Localization__Mode", localizationMode)
            .WithEnvironment("Localization__Language", localizationLanguage);
    }

    foreach (IResourceBuilder<DotnetProjectResource> supportContact in new[] { api, worker })
    {
        _ = supportContact
            .WithEnvironment("Support__Email", supportEmail)
            .WithEnvironment("Support__Url", supportUrl);
    }

    _ = api
        .WithEnvironment("Passkeys__ServerDomain", siteAddress)
        .WithEnvironment("ApiReference__Enabled", apiReferenceEnabled)
        .WithEnvironment("DataProtection__PreviousKeyEncryptionKeys", dataProtectionPreviousKeys)
        .WithEnvironment("ForwardedHeaders__KnownNetworks__0", composeNetworkSubnet)
        .WithEnvironment("OTEL_EXPORTER_OTLP_HEADERS", otlpApiKeyHeader);
    _ = worker.WithEnvironment("OTEL_EXPORTER_OTLP_HEADERS", otlpApiKeyHeader);

    IResourceBuilder<ContainerResource> proxy = builder.AddDockerfile("proxy", "../..", "src/proxy/Dockerfile")
        .WithHttpEndpoint(port: 80, targetPort: 80, name: "http", isProxied: false)
        .WithHttpsEndpoint(port: 443, targetPort: 443, name: "https", isProxied: false)
        .WithEnvironment("ENVIRONMENT", environmentName)
        .WithEnvironment("SITE_ADDRESS", siteAddress)
        .WithEnvironment("DASHBOARD_ADDRESS", dashboardAddress)
        .WithEnvironment("ACME_EMAIL", acmeEmail)
        .WithEnvironment("API_UPSTREAM", api.GetEndpoint("http"))
        .WithEnvironment("DASHBOARD_UPSTREAM", composeDashboardUpstream)
        .WithExternalHttpEndpoints()
        .WithVolume("caddy-data", "/data")
        .WaitFor(api);

    _ = builder.AddDockerfile(backupServiceName, "..", "backup/Dockerfile")
        .WithEnvironment("POSTGRES_HOST", postgresServiceName)
        .WithEnvironment("POSTGRES_PORT", "5432")
        .WithEnvironment("POSTGRES_USER", "postgres")
        .WithEnvironment("POSTGRES_PASSWORD", postgres.Resource.PasswordParameter)
        .WithEnvironment("STORAGE_SERVICE_URL", rustFs.GetEndpoint("s3"))
        .WithEnvironment("STORAGE_ACCESS_KEY", rustFsAccessKey)
        .WithEnvironment("STORAGE_SECRET_KEY", rustFsSecretKey)
        .WithEnvironment("STORAGE_BUCKET", storageBucket)
        .WithEnvironment("BACKUP_REPOSITORY", backupRepository)
        .WithEnvironment("BACKUP_ENCRYPTION_PASSWORD", backupEncryptionPassword)
        .WithEnvironment("BACKUP_S3_ACCESS_KEY", backupS3AccessKey)
        .WithEnvironment("BACKUP_S3_SECRET_KEY", backupS3SecretKey)
        .WithEnvironment("BACKUP_S3_REGION", backupS3Region)
        .WithEnvironment("BACKUP_SCHEDULE", backupSchedule)
        .WithEnvironment("BACKUP_CHECK_SCHEDULE", backupCheckSchedule)
        .WithEnvironment("BACKUP_KEEP_DAILY", backupKeepDaily)
        .WithEnvironment("BACKUP_KEEP_WEEKLY", backupKeepWeekly)
        .WithEnvironment("BACKUP_KEEP_MONTHLY", backupKeepMonthly)
        .WithEnvironment("BACKUP_HEALTHCHECK_URL", backupHealthcheckUrl)
        .WithVolume("backup-state", "/var/lib/backup")
        .WaitFor(postgres)
        .WaitFor(rustFs)
        .WaitForCompletion(bootstrap);
}
else
{
    IResourceBuilder<ParameterResource> mailPitUiPassword = builder.AddParameter(
        "mailpit-ui-password",
        new GenerateParameterDefault { MinLength = 24, Special = false },
        secret: true,
        persist: true);

    IResourceBuilder<MailPitContainerResource> mailPit = builder.AddMailPit("mailpit", httpPort: mailPitHttpHostPort, smtpPort: mailPitSmtpHostPort)
        .WithImageTag(mailPitImageTag)
        .WithDataVolume("mailpit-data", isReadOnly: false)
        .WithEnvironment("MP_UI_AUTH", ReferenceExpression.Create($"{mailPitUiUsername}:{mailPitUiPassword}"));

    EndpointReference smtpEndpoint = mailPit.GetEndpoint("smtp");

    _ = api.WithReference(mailPit).WaitFor(mailPit);

    foreach (IResourceBuilder<DotnetProjectResource> mailSender in new[] { bootstrap, worker })
    {
        _ = mailSender
            .WithReference(mailPit)
            .WaitFor(mailPit)
            .WithEnvironment("Smtp__Host", smtpEndpoint.Property(EndpointProperty.Host))
            .WithEnvironment("Smtp__Port", smtpEndpoint.Property(EndpointProperty.Port))
            .WithEnvironment("Smtp__SecureSocketOptions", "None")
            .WithEnvironment("Smtp__FromAddress", localSmtpFromAddress)
            .WithEnvironment("Site__PublicUrl", localPublicUrl);
    }

    foreach (IResourceBuilder<DotnetProjectResource> localized in new[] { api, bootstrap, worker })
    {
        _ = localized
            .WithEnvironment("Localization__Mode", "multi")
            .WithEnvironment("Localization__Language", "en");
    }

    _ = api
        .WithEnvironment("Passkeys__ServerDomain", localPasskeyDomain)
        .WithEnvironment("Support__Email", localSupportEmail)
        .WithEnvironment("Support__Url", localSupportUrl);

    IResourceBuilder<JavaScriptAppResource> web = builder.AddJavaScriptApp("web", "../web", "start")
        .WithNpm(install: true, installCommand: "ci")
        .WithArgs("--", "--configuration", "en", "--host", "127.0.0.1", "--port", webDevPort.ToString(CultureInfo.InvariantCulture))
        .WithHttpEndpoint(port: webDevPort, targetPort: webDevPort, name: "http", isProxied: false)
        .WithHttpHealthCheck("/");

    _ = builder.AddContainer("proxy", "caddy", caddyImageTag)
        .WithHttpsEndpoint(port: localHttpsPort, targetPort: 443, name: "https", isProxied: false)
        .WithEndpoint("https", endpoint => endpoint.TargetHost = "0.0.0.0")
        .WithBindMount("../proxy/Caddyfile", "/etc/caddy/Caddyfile", isReadOnly: true)
        .WithVolume("caddy-data", "/data")
        .WithEnvironment("ENVIRONMENT", "local")
        .WithEnvironment("WEB_MODE", "dev")
        .WithEnvironment("WEB_DEV_UPSTREAM", web.GetEndpoint("http"))
        .WithEnvironment("API_UPSTREAM", api.GetEndpoint("http"))
        .WithEnvironment("DASHBOARD_UPSTREAM", localDashboardUpstream)
        .WithEnvironment("RABBITMQ_UPSTREAM", rabbitMq.GetEndpoint("management"))
        .WithEnvironment("RUSTFS_UPSTREAM", rustFs.GetEndpoint("console"))
        .WithEnvironment("MAILPIT_UPSTREAM", mailPit.GetEndpoint("http"))
        .WaitFor(web)
        .WaitFor(api);
}

builder.Build().Run();

static Healthcheck CreateComposeHealthcheck(string command)
{
    return new Healthcheck
    {
        Test = ["CMD-SHELL", command],
        Interval = "5s",
        Timeout = "5s",
        Retries = 24,
        StartPeriod = "10s",
    };
}