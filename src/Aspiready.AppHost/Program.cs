using System.Globalization;

using Aspire.Hosting.Docker;
using Aspire.Hosting.Docker.Resources.ComposeNodes;
using Aspire.Hosting.Docker.Resources.ServiceNodes;
using Aspire.Hosting.Dotnet;
using Aspire.Hosting.JavaScript;

IDistributedApplicationBuilder builder = DistributedApplication.CreateBuilder(args);

const string postgresImageTag = "19.0";
const string rabbitMqImageTag = "4.4.1-management";
const string valkeyImageTag = "9.2.1";
const string mailPitImageTag = "v1.34.1";
const string rustFsImageTag = "1.0.7";
const string caddyImageTag = "2.11.9";
const string dashboardImageRegistry = "mcr.microsoft.com";
const string dashboardImage = "aspire/dashboard";
const string dashboardImageTag = "17.0.0";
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
const string composeRestartPolicy = "unless-stopped";
const string composeDashboardServiceName = "compose-dashboard";
const string aspNetCoreForwardedHeadersKey = "ASPNETCORE_FORWARDEDHEADERS_ENABLED";
const string composeNetworkName = "aspire";
const string composeNetworkSubnet = "172.30.0.0/24";
const string composeDashboardUpstream = "compose-dashboard:18888";
const string mailPitUiUsername = "aspiready";
const string localDashboardUpstream = "https://host.containers.internal:17025";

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
    .WithDataVolume();

IResourceBuilder<PostgresDatabaseResource> platformDatabase = postgres.AddDatabase("platform");

IResourceBuilder<RabbitMQServerResource> rabbitMq = builder.AddRabbitMQ("rabbitmq", port: rabbitMqAmqpHostPort)
    .WithManagementPlugin(port: rabbitMqManagementHostPort)
    .WithImageTag(rabbitMqImageTag)
    .WithDataVolume();

IResourceBuilder<ValkeyResource> valkey = builder.AddValkey("valkey", port: valkeyHostPort)
    .WithImageTag(valkeyImageTag)
    .WithDataVolume();

IResourceBuilder<ContainerResource> rustFs = builder.AddContainer("rustfs", "rustfs/rustfs", rustFsImageTag)
    .WithHttpEndpoint(port: rustFsS3HostPort, targetPort: 9000, name: "s3")
    .WithHttpEndpoint(port: rustFsConsoleHostPort, targetPort: 9001, name: "console")
    .WithEnvironment("RUSTFS_ACCESS_KEY", rustFsAccessKey)
    .WithEnvironment("RUSTFS_SECRET_KEY", rustFsSecretKey)
    .WithVolume("rustfs-data", "/data")
    .WithHttpHealthCheck("/health", endpointName: "s3");

IResourceBuilder<DotnetProjectResource> api = builder.AddDotnetProject("api", "../Aspiready.Api/Aspiready.Api.csproj")
    .WithReference(platformDatabase)
    .WithReference(rabbitMq)
    .WithReference(valkey)
    .WithEnvironment("Storage__ServiceUrl", rustFs.GetEndpoint("s3"))
    .WithEnvironment("Storage__AccessKey", rustFsAccessKey)
    .WithEnvironment("Storage__SecretKey", rustFsSecretKey)
    .WithEndpoint("http", endpoint => endpoint.Port = apiHostPort)
    .WaitFor(platformDatabase)
    .WaitFor(rabbitMq)
    .WaitFor(valkey)
    .WaitFor(rustFs)
    .WithHttpHealthCheck("/health/ready");

IResourceBuilder<DotnetProjectResource> worker = builder.AddDotnetProject("worker", "../Aspiready.Worker/Aspiready.Worker.csproj")
    .WithReference(platformDatabase)
    .WithReference(rabbitMq)
    .WithReference(valkey)
    .WithEnvironment("Storage__ServiceUrl", rustFs.GetEndpoint("s3"))
    .WithEnvironment("Storage__AccessKey", rustFsAccessKey)
    .WithEnvironment("Storage__SecretKey", rustFsSecretKey)
    .WaitFor(platformDatabase)
    .WaitFor(rabbitMq)
    .WaitFor(valkey)
    .WaitFor(rustFs)
    .PublishAsDockerComposeService((_, service) => service.Healthcheck = new Healthcheck
    {
        Test = ["CMD", "/app/Aspiready.Worker", "health"],
        Interval = "30s",
        Timeout = "10s",
        Retries = 3,
        StartPeriod = "30s",
    });

if (builder.ExecutionContext.IsPublishMode)
{
    ReferenceExpression otlpApiKeyHeader = ReferenceExpression.Create($"x-otlp-api-key={dashboardOtlpApiKey}");

    IResourceBuilder<ParameterResource> environmentName = builder.AddParameter("environment");
    IResourceBuilder<ParameterResource> siteAddress = builder.AddParameter("site-address");
    IResourceBuilder<ParameterResource> dashboardAddress = builder.AddParameter("dashboard-address");
    IResourceBuilder<ParameterResource> acmeEmail = builder.AddParameter("acme-email");
    IResourceBuilder<ParameterResource> apiReferenceEnabled = builder.AddParameter("api-reference-enabled");

    _ = api
        .WithEnvironment("ApiReference__Enabled", apiReferenceEnabled)
        .WithEnvironment("ForwardedHeaders__KnownNetworks__0", composeNetworkSubnet)
        .WithEnvironment("OTEL_EXPORTER_OTLP_HEADERS", otlpApiKeyHeader);
    _ = worker.WithEnvironment("OTEL_EXPORTER_OTLP_HEADERS", otlpApiKeyHeader);

    IResourceBuilder<ContainerResource> proxy = builder.AddDockerfile("proxy", "..", "proxy/Dockerfile")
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

    _ = api.WithReference(mailPit).WaitFor(mailPit);
    _ = worker.WithReference(mailPit).WaitFor(mailPit);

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