// --------------------------------------------------------------------------------------------------------------------
// <copyright file="Program.cs" company="Starion Group S.A.">
//    Copyright (c) 2015-2024 Starion Group S.A.
//
//    Author: Sam Gerené, Alex Vorobiev, Alexander van Delft, Nathanael Smiechowski, Antoine Théate
//
//    This file is part of CDP4-COMET Webservices Community Edition. 
//    The CDP4-COMET Webservices Community Edition is the STARION implementation of ECSS-E-TM-10-25 Annex A and Annex C.
//
//    The CDP4-COMET Webservices Community Edition is free software; you can redistribute it and/or
//    modify it under the terms of the GNU Affero General Public
//    License as published by the Free Software Foundation; either
//    version 3 of the License, or (at your option) any later version.
//
//    The CDP4-COMET Webservices Community Edition is distributed in the hope that it will be useful,
//    but WITHOUT ANY WARRANTY; without even the implied warranty of
//    MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the GNU
//    GNU Affero General Public License for more details.
//
//    You should have received a copy of the GNU Affero General Public License
//    along with this program.  If not, see <http://www.gnu.org/licenses/>.
// </copyright>
// --------------------------------------------------------------------------------------------------------------------

namespace CometServer
{
    using System;
    using System.Configuration;
    using System.Runtime.InteropServices;
    using System.Threading.Tasks;

    using Autofac.Extensions.DependencyInjection;

    using CDP4ServicesMessaging.Services.BackgroundMessageProducers;

    using CometServer.Configuration;
    using CometServer.Resources;

    using Microsoft.Extensions.Hosting;
    using Microsoft.AspNetCore.Hosting;
    using Microsoft.Extensions.DependencyInjection;
    using Microsoft.Extensions.Logging;

    using Serilog;

    using ILogger = Microsoft.Extensions.Logging.ILogger;

    /// <summary>
    /// The <see cref="Program"/> is the entry point for the console application
    /// </summary>
    public class Program
    {
        /// <summary>
        /// The entry point of the application
        /// </summary>
        /// <param name="args">
        /// the command line arguments
        /// </param>
        public static async Task<int> Main(string[] args)
        {
            Console.Title = "CDP4-COMET WebServices";

            var builder = Host.CreateDefaultBuilder(args)
                .UseServiceProviderFactory(new AutofacServiceProviderFactory())
                .ConfigureWebHostDefaults(webHostBuilder =>
                {
                    webHostBuilder
                        .UseKestrel(options =>
                            options.AllowSynchronousIO = true
                        )
                        .UseStartup<Startup>();
                })
                .UseSerilog((hostingContext, loggerConfiguration) =>
                {
                    // the sinks, the console included, come from the Serilog section of the configuration only:
                    // adding one here as well writes every log line twice
                    loggerConfiguration
                        .ReadFrom.Configuration(hostingContext.Configuration);
                });
            
            var host = builder.Build();

            var logger = host.Services.GetService<ILogger<Program>>();
            var backgroundMessageProducer = host.Services.GetService<IBackgroundThingsMessageProducer>();

            try
            {
                LogVersion(logger, host.Services.GetService<IResourceLoader>());

                LogConfiguration(logger, host.Services.GetService<IAppConfigService>().AppConfig);

                await host.RunAsync();

                return LogTermination(logger, Environment.ExitCode);
            }
            catch (Exception e)
            {
                return LogStartupException(logger, e);
            }
            finally
            {
                if (backgroundMessageProducer is not null)
                {
                    await backgroundMessageProducer.DequeueAsync();
                }
            }
        }

        /// <summary>
        /// Logs the logo, the version and the .NET runtime
        /// </summary>
        /// <param name="logger">
        /// The <see cref="ILogger"/>
        /// </param>
        /// <param name="resourceLoader">
        /// The <see cref="IResourceLoader"/> that provides the logo and the version
        /// </param>
        internal static void LogVersion(ILogger logger, IResourceLoader resourceLoader)
        {
            if (logger.IsEnabled(LogLevel.Information))
            {
                logger.LogInformation(resourceLoader.QueryLogo());
            }

            logger.LogInformation("################################################################");

            if (logger.IsEnabled(LogLevel.Information))
            {
                logger.LogInformation("Starting CDP4-COMET Services v{Version}", resourceLoader.QueryVersion());
            }

            if (logger.IsEnabled(LogLevel.Information))
            {
                logger.LogInformation("Runtime: {FrameworkDescription} on {OSDescription} ({RuntimeIdentifier})", RuntimeInformation.FrameworkDescription, RuntimeInformation.OSDescription, RuntimeInformation.RuntimeIdentifier);
            }
        }

        /// <summary>
        /// Logs the loaded configuration
        /// </summary>
        /// <param name="logger">
        /// The <see cref="ILogger"/>
        /// </param>
        /// <param name="appConfig">
        /// The loaded <see cref="AppConfig"/>
        /// </param>
        internal static void LogConfiguration(ILogger logger, AppConfig appConfig)
        {
            logger.LogInformation("Configuration Loaded:");

            var midtier = appConfig.Midtier;

            if (logger.IsEnabled(LogLevel.Information))
            {
                logger.LogInformation("Midtier-UploadDirectory: {UploadDirectory}", midtier.UploadDirectory);
            }

            if (logger.IsEnabled(LogLevel.Information))
            {
                logger.LogInformation("Midtier-FileStorageDirectory: {FileStorageDirectory}", midtier.FileStorageDirectory);
            }

            if (logger.IsEnabled(LogLevel.Information))
            {
                logger.LogInformation("Midtier-TemporaryFileStorageDirectory: {TemporaryFileStorageDirectory}", midtier.TemporaryFileStorageDirectory);
            }

            if (logger.IsEnabled(LogLevel.Information))
            {
                logger.LogInformation("Midtier-IsExportEnabled: {IsExportEnabled}", midtier.IsExportEnabled);
            }

            if (logger.IsEnabled(LogLevel.Information))
            {
                logger.LogInformation("Midtier-ExportDirectory: {ExportDirectory}", midtier.ExportDirectory);
            }

            if (logger.IsEnabled(LogLevel.Information))
            {
                logger.LogInformation("Midtier-BacktierWaitTime: {BacktierWaitTime}", midtier.BacktierWaitTime);
            }

            if (logger.IsEnabled(LogLevel.Information))
            {
                logger.LogInformation("Changelog-CollectChanges: {CollectChanges}", appConfig.Changelog.CollectChanges);
            }

            if (logger.IsEnabled(LogLevel.Information))
            {
                logger.LogInformation("Changelog-AllowEmailNotification: {AllowEmailNotification}", appConfig.Changelog.AllowEmailNotification);
            }

            var backtier = appConfig.Backtier;

            if (logger.IsEnabled(LogLevel.Information))
            {
                logger.LogInformation("Backtier-HostName: {HostName}", backtier.HostName);
            }

            if (logger.IsEnabled(LogLevel.Information))
            {
                logger.LogInformation("Backtier-Port: {Port}", backtier.Port);
            }

            if (logger.IsEnabled(LogLevel.Information))
            {
                logger.LogInformation("Backtier-Database: {Database}", backtier.Database);
            }

            if (logger.IsEnabled(LogLevel.Information))
            {
                logger.LogInformation("Backtier-DatabaseRestore: {DatabaseRestore}", backtier.DatabaseRestore);
            }

            if (logger.IsEnabled(LogLevel.Information))
            {
                logger.LogInformation("Backtier-DatabaseManage: {DatabaseManage}", backtier.DatabaseManage);
            }

            if (logger.IsEnabled(LogLevel.Information))
            {
                logger.LogInformation("Backtier-StatementTimeout: {StatementTimeout}", backtier.StatementTimeout);
            }

            if (logger.IsEnabled(LogLevel.Information))
            {
                logger.LogInformation("Backtier-ConnectionTimeout: {ConnectionTimeout}", backtier.ConnectionTimeout);
            }

            if (logger.IsEnabled(LogLevel.Information))
            {
                logger.LogInformation("Backtier-Keepalive: {Keepalive}", backtier.Keepalive);
            }

            if (logger.IsEnabled(LogLevel.Information))
            {
                logger.LogInformation("Backtier-MaximumPoolSize: {MaximumPoolSize}", backtier.MaximumPoolSize);
            }

            if (logger.IsEnabled(LogLevel.Information))
            {
                logger.LogInformation("Backtier-IsDbSeedEnabled: {IsDbSeedEnabled}", backtier.IsDbSeedEnabled);
            }

            if (logger.IsEnabled(LogLevel.Information))
            {
                logger.LogInformation("Backtier-IsDbImportEnabled: {IsDbImportEnabled}", backtier.IsDbImportEnabled);
            }

            if (logger.IsEnabled(LogLevel.Information))
            {
                logger.LogInformation("Backtier-IsDbRestoreEnabled: {IsDbRestoreEnabled}", backtier.IsDbRestoreEnabled);
            }

            if (logger.IsEnabled(LogLevel.Information))
            {
                logger.LogInformation("Backtier-SslMode: {SslMode}", backtier.SslMode);
            }

            var rootCertificate = backtier.GetEffectiveRootCertificate();

            if (logger.IsEnabled(LogLevel.Information))
            {
                logger.LogInformation("Backtier-RootCertificate: {RootCertificate} ({RootCertificateSource})", rootCertificate.Path ?? "none", rootCertificate.Source);
            }

            if (logger.IsEnabled(LogLevel.Information))
            {
                logger.LogInformation("Backtier-ClientCertificate: {ClientCertificate}", string.IsNullOrWhiteSpace(backtier.ClientCertificate) ? "none" : backtier.ClientCertificate);
            }

            if (logger.IsEnabled(LogLevel.Information))
            {
                logger.LogInformation("Backtier-CheckCertificateRevocation: {CheckCertificateRevocation}", backtier.CheckCertificateRevocation);
            }

            if (logger.IsEnabled(LogLevel.Information))
            {
                logger.LogInformation("ThingsMessageProducer-IsEnabled: {IsEnabled}", appConfig.ServiceMessagingConfig.IsEnabled);
            }

            logger.LogInformation("################################################################");

            logger.LogInformation("CDP4-COMET REST API is starting, requests are accepted once the data store has been checked and the migrations have run");
        }

        /// <summary>
        /// Logs how the host terminated
        /// </summary>
        /// <param name="logger">
        /// The <see cref="ILogger"/>
        /// </param>
        /// <param name="exitCode">
        /// The exit code set while the host ran; not 0 when the startup failed
        /// </param>
        /// <returns>
        /// The exit code of the process
        /// </returns>
        internal static int LogTermination(ILogger logger, int exitCode)
        {
            if (exitCode != 0)
            {
                if (logger.IsEnabled(LogLevel.Critical))
                {
                    logger.LogCritical("Terminated CDP4-COMET WebServices because the startup failed, see the errors above (exit code {ExitCode})", exitCode);
                }

                return exitCode;
            }

            logger.LogInformation("Terminated CDP4-COMET WebServices cleanly");
            return 0;
        }

        /// <summary>
        /// Logs an exception that stopped the startup
        /// </summary>
        /// <param name="logger">
        /// The <see cref="ILogger"/>
        /// </param>
        /// <param name="exception">
        /// The exception
        /// </param>
        /// <returns>
        /// The exit code of the process
        /// </returns>
        internal static int LogStartupException(ILogger logger, Exception exception)
        {
            var configurationError = FindConfigurationError(exception);

            if (configurationError != null)
            {
                // an invalid setting: the message says what to change, the stack trace only helps when debugging

                if (logger.IsEnabled(LogLevel.Critical))
                {
                    logger.LogCritical("Terminated CDP4-COMET WebServices because of an invalid configuration: {ConfigurationError}", configurationError.Message);
                }

                if (logger.IsEnabled(LogLevel.Debug))
                {
                    logger.LogDebug(exception, "The configuration could not be loaded");
                }

                return -1;
            }

            logger.LogCritical(exception, "An unhandled exception occurred during startup-bootstrapping");
            return -1;
        }

        /// <summary>
        /// Finds a <see cref="ConfigurationErrorsException"/> in the exception or its inner exceptions, for instance when
        /// the dependency injection container wraps it while creating the <see cref="IAppConfigService"/>
        /// </summary>
        /// <param name="exception">
        /// The exception
        /// </param>
        /// <returns>
        /// The <see cref="ConfigurationErrorsException"/>, or null when there is none
        /// </returns>
        internal static ConfigurationErrorsException FindConfigurationError(Exception exception)
        {
            for (var current = exception; current != null; current = current.InnerException)
            {
                if (current is ConfigurationErrorsException configurationErrorsException)
                {
                    return configurationErrorsException;
                }
            }

            return null;
        }
    }
}
