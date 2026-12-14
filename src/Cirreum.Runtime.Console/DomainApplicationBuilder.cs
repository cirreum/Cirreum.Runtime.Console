namespace Cirreum.Runtime;

using Azure.Monitor.OpenTelemetry.Exporter;
using Cirreum.Conductor.Configuration;
using Cirreum.Logging.Deferred;
using Cirreum.Runtime.Diagnostics;
using Microsoft.Extensions.Diagnostics.Metrics;
using Microsoft.Extensions.Logging.Console;
using OpenTelemetry;
using OpenTelemetry.Exporter;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;
using System.Reflection;

/// <summary>
/// A builder for a Cirreum console application and its services.
/// </summary>
public sealed class DomainApplicationBuilder
	: IDomainApplicationBuilder, IHostApplicationBuilder {

	private Action<ConductorOptionsBuilder>? _conductorConfiguration;
	private readonly HostApplicationBuilder _innerBuilder;

	internal static DomainApplicationBuilder CreateAndConfigureBuilder(
		string[] args,
		int shutdownTimeoutMinutes) {
		var builder = new DomainApplicationBuilder(Host.CreateApplicationBuilder(args));
		builder.ConfigureBuilder(shutdownTimeoutMinutes);
		return builder;
	}

	private DomainApplicationBuilder(HostApplicationBuilder hostApplicationBuilder) {
		this._innerBuilder = hostApplicationBuilder;
	}

	/// <summary>
	/// Gets the messages logged so far through the deferred logger.
	/// </summary>
	/// <returns>The deferred log messages.</returns>
	public IEnumerable<string> GetDeferredLogMessages() {
		return Logger.GetAll().Select(e => e.Message);
	}

	IConfigurationManager IHostApplicationBuilder.Configuration => this._innerBuilder.Configuration;

	/// <summary>
	/// Gets the configuration of the application.
	/// </summary>
	public ConfigurationManager Configuration => this._innerBuilder.Configuration;

	/// <summary>
	/// Gets the environment the application runs in.
	/// </summary>
	public IHostEnvironment Environment => this._innerBuilder.Environment;

	/// <summary>
	/// Gets the logging builder.
	/// </summary>
	public ILoggingBuilder Logging => this._innerBuilder.Logging;

	/// <summary>
	/// Gets the metrics builder.
	/// </summary>
	public IMetricsBuilder Metrics => this._innerBuilder.Metrics;

	/// <summary>
	/// Gets the services of the application.
	/// </summary>
	public IServiceCollection Services => this._innerBuilder.Services;

	IDictionary<object, object> IHostApplicationBuilder.Properties => ((IHostApplicationBuilder)this._innerBuilder).Properties;

	void IHostApplicationBuilder.ConfigureContainer<TContainerBuilder>(IServiceProviderFactory<TContainerBuilder> factory, Action<TContainerBuilder>? configure) {
		this._innerBuilder.ConfigureContainer(factory, configure);
	}

	/// <summary>
	/// Configures Conductor. Successive calls are applied in order.
	/// </summary>
	/// <param name="configure">The configuration to apply.</param>
	/// <returns>This builder.</returns>
	public IDomainApplicationBuilder ConfigureConductor(Action<ConductorOptionsBuilder> configure) {
		ArgumentNullException.ThrowIfNull(configure);
		var previousConfig = this._conductorConfiguration;
		this._conductorConfiguration = options => {
			previousConfig?.Invoke(options);
			configure(options);
		};
		return this;
	}

	/// <summary>
	/// Builds the application.
	/// </summary>
	/// <returns>The built <see cref="DomainApplication"/>.</returns>
	public DomainApplication Build() {
		return this.BuildDomainCore();
	}

	/// <summary>
	/// Builds the application with the domain assemblies given.
	/// </summary>
	/// <param name="configureDomainServices">Names the assemblies that hold the domain.</param>
	/// <returns>The built <see cref="DomainApplication"/>.</returns>
	public DomainApplication Build(Action<DomainServicesBuilder> configureDomainServices) {
		ArgumentNullException.ThrowIfNull(configureDomainServices);
		var domainBuilder = new DomainServicesBuilder();
		configureDomainServices(domainBuilder);
		return this.Build();
	}

	/// <summary>
	/// Builds the application with the domain assembly that contains
	/// <typeparamref name="TDomainMarker"/>.
	/// </summary>
	/// <typeparam name="TDomainMarker">A type in the domain assembly.</typeparam>
	/// <returns>The built <see cref="DomainApplication"/>.</returns>
	public DomainApplication Build<TDomainMarker>() {
		return this.Build(domain => domain.AddAssemblyContaining<TDomainMarker>());
	}

	private void ConfigureBuilder(int shutdownTimeoutMinutes) {

		// ******************************************************************************
		// Domain RuntimeType and DomainEnvironment
		//
		const DomainRuntimeType runtimeType = DomainRuntimeType.Console;
		((IHostApplicationBuilder)this).Properties[DomainContext.RuntimeTypeKey] = runtimeType;
		this.Services.AddSingleton<IDomainEnvironment>(sp => {
			var hostEnv = sp.GetRequiredService<IHostEnvironment>();
			return new DomainEnvironment(hostEnv.ApplicationName, hostEnv.EnvironmentName, runtimeType);
		});

		// ******************************************************************************
		// Host defaults
		//

		// Standard output is the program's output; every log line goes to standard error.
		this.Services.Configure<ConsoleLoggerOptions>(options => {
			options.LogToStandardErrorThreshold = LogLevel.Trace;
		});

		// Allow more time to shutdown
		if (shutdownTimeoutMinutes > 0) {
			this.Services
				.Configure<HostOptions>(options => {
					options.ShutdownTimeout = TimeSpan.FromMinutes(shutdownTimeoutMinutes);
				});
		}

		// Default Memory Caching
		this.Services.AddMemoryCache(options => {
			options.TrackStatistics = !this.Environment.IsProduction();
		});

		// Open Telemetry
		this.ConfigureTelemetry();

		// ******************************************************************************
		// Cirreum (Infrastructure) Services
		//
		this.Services.AddCoreServices();

	}

	private void ConfigureTelemetry() {

		var diagnosticSection = this.Configuration.GetSection(DiagnosticsOptions.DiagnosticsConfigurationName);
		var diagnosticOptions = diagnosticSection?.Get<DiagnosticsOptions>();
		if (diagnosticOptions?.Disabled is true) {
			return;
		}

		// Basic Logging Options
		this.Logging.AddOpenTelemetry(logging => {
			logging.IncludeFormattedMessage = true;
			logging.IncludeScopes = true;
		});

		// Open Telemetry
		var appNamespace = diagnosticOptions?.ServiceNamespace ?? "app.backend";
		var asmName = Assembly.GetEntryAssembly()?.GetName();
		var appVersion = asmName?.Version?.ToString() ?? "0.0.0";
		var appName = this.Environment.ApplicationName;
		var appId = System.Environment.MachineName ?? Guid.NewGuid().ToString("n");
		var otelBuilder = this.Services.AddOpenTelemetry()
			.ConfigureResource(resource =>
				resource.AddService(
					serviceName: appName,
					serviceNamespace: appNamespace,
					serviceVersion: appVersion,
					serviceInstanceId: appId))
			.AddCirreum()
			.WithMetrics(metrics => {
				metrics.AddHttpClientInstrumentation()
					   .AddRuntimeInstrumentation();
			})
			.WithTracing(tracing => {
				var samplingRatio =
					diagnosticOptions?.TraceSamplingRatio
					?? (this.Environment.IsDevelopment()
						? 1.0
						: 0.2);
				tracing.SetSampler(new TraceIdRatioBasedSampler(samplingRatio));
				tracing.AddHttpClientInstrumentation();
			});

		// OTLP Exporter
		var otlpExporter = diagnosticOptions?.OtlpExporter;
		var otlpEndpoint = this.Configuration[DiagnosticsConfigurationKeys.OtlpEndpoint] ?? otlpExporter?.OtlpEndpoint;
		if (otlpEndpoint.HasValue() && otlpExporter?.Disabled is not true) {
			if (otlpExporter?.OtlpProtocol is not null) {
				var protocol = otlpExporter.OtlpProtocol.Equals(DiagnosticsConfigurationKeys.OtelHttpProtocol, StringComparison.OrdinalIgnoreCase)
					? OtlpExportProtocol.HttpProtobuf
					: OtlpExportProtocol.Grpc;
				otelBuilder.UseOtlpExporter(protocol, new Uri(otlpEndpoint));
			} else {
				otelBuilder.UseOtlpExporter(); // Uses env var
			}
		}

		// Azure Monitor (AppInsights) Exporter
		var azureMonitor = diagnosticOptions?.AzureMonitor;
		var appInsightConnStr = this.ResolveAppInsightsConnectionString(azureMonitor);
		if (appInsightConnStr.HasValue() && azureMonitor?.Disabled is not true) {
			otelBuilder
				.UseAzureMonitorExporter(o => {
					o.ConnectionString = appInsightConnStr;
					if (azureMonitor?.EnableDefaultCredentials is true) {
						o.Credential = new Azure.Identity.DefaultAzureCredential();
					}
					if (this.Environment.IsDevelopment() is false) {
						o.SamplingRatio = 0.5F;
					}
					if (azureMonitor?.IsDistributedTracingEnabled is true) {
						o.Diagnostics.IsDistributedTracingEnabled = true;
					}
				});
		}

	}

	private string? ResolveAppInsightsConnectionString(AzureMonitorOptions? azureMonitor) {
		return System.Environment.GetEnvironmentVariable(
				DiagnosticsConfigurationKeys.AppInsightsConnectionStringEnv)
			?? this.Configuration[DiagnosticsConfigurationKeys.AzureMonitorConnectionString]
			?? this.Configuration[DiagnosticsConfigurationKeys.ApplicationInsightsConnectionString]
			?? this.Configuration.GetConnectionString(DiagnosticsConfigurationKeys.ApplicationInsightsConnectionStringKey)
			?? azureMonitor?.ApplicationInsights;
	}

	private static void ValidateDeferredLogs() {
		var issues = new[] {
			(Level: LogLevel.Warning, Logs: Logger.GetAll(LogLevel.Warning)),
			(Level: LogLevel.Error, Logs: Logger.GetAll(LogLevel.Error)),
			(Level: LogLevel.Critical, Logs: Logger.GetAll(LogLevel.Critical))
		};

		foreach (var (level, logs) in issues) {
			if (logs.Any()) {
				throw new InvalidOperationException(
					$"Configuration validation failed. The following {level} items were found:\n" +
					string.Join("\n", logs.Select(l => l.Message))
				);
			}
		}
	}

	private DomainApplication BuildDomainCore() {

		// ******************************************************************************
		// Initializers
		//
		this.Services.AddApplicationInitializers();

		// ******************************************************************************
		// Authorization Services
		//
		this.Services.AddDefaultAuthorizationEvaluator();
		this.Services.AddGrantAuthorization(this.Configuration);
		this.Services.AddResourceAccess(_ => { });

		// ******************************************************************************
		// App Domain - Conductor/FluentValidation/FluentAuthorization
		//
		this.Services.AddDomainServices(this.Configuration, this._conductorConfiguration);

		// ******************************************************************************
		// Ensure no build issues
		//
		ValidateDeferredLogs();

		return new(this._innerBuilder.Build());

	}

}