// --------------------------------------------------------------------------------------------------------------------
// <copyright file="AuthenticationPluginInjector.cs" company="Starion Group S.A.">
//    Copyright (c) 2015-2026 Starion Group S.A.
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

namespace CometServer.Authentication
{
    using System;
    using System.Collections.Generic;
    using System.Collections.ObjectModel;
    using System.Diagnostics;
    using System.IO;
    using System.Linq;
    using System.Reflection;

    using Autofac;
    using Autofac.Core;

    using CDP4Authentication;

    using CometServer.Configuration;

    using Microsoft.Extensions.Logging;

    /// <summary>
    /// The injector loads up authenticator plugins.
    /// </summary>
    public class AuthenticationPluginInjector : ICometAuthenticationPluginInjector, IDisposable
    {
        /// <summary>
        /// A collection of <see cref="Assembly" /> that has been discovered
        /// </summary>
        private readonly List<Assembly> discoveredAssemblies = [];

        /// <summary>
        /// The one line descriptions of the plugin folders that could not be loaded
        /// </summary>
        private readonly List<string> loadErrors = [];

        /// <summary>
        /// The name of the folder where all authentication modules reside.
        /// </summary>
        private const string AuthenticatorPluginFolder = "Authentication";

        /// <summary>
        /// The <see cref="ILogger"/> used to log
        /// </summary>
        private readonly ILogger<AuthenticationPluginInjector> logger;

        /// <summary>
        /// Initializes a new instance of the <see cref="AuthenticationPluginInjector"/> class that loads the plugins
        /// from the Authentication folder next to the binaries
        /// </summary>
        /// <param name="logger">
        /// The <see cref="ILogger"/> used to log
        /// </param>
        public AuthenticationPluginInjector(ILogger<AuthenticationPluginInjector> logger)
            : this(logger, Path.Combine(AppDomain.CurrentDomain.RelativeSearchPath ?? AppDomain.CurrentDomain.BaseDirectory, AuthenticatorPluginFolder))
        {
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="AuthenticationPluginInjector"/> class that loads the plugins
        /// from the specified folder
        /// </summary>
        /// <param name="logger">
        /// The <see cref="ILogger"/> used to log
        /// </param>
        /// <param name="pluginFolder">
        /// The folder that holds one subfolder per plugin
        /// </param>
        internal AuthenticationPluginInjector(ILogger<AuthenticationPluginInjector> logger, string pluginFolder)
        {
            this.logger = logger;
            this.PluginFolder = pluginFolder;
            AppDomain.CurrentDomain.AssemblyResolve += this.OnAssemblyResolve;

            this.Plugins = this.LoadPlugins();
            this.LoadErrors = this.loadErrors.AsReadOnly();

            foreach (var authenticatorConnector in this.Plugins.SelectMany(authenticatorPlugin => authenticatorPlugin.Connectors))
            {
                if (logger.IsEnabled(LogLevel.Information))
                {
                    logger.LogInformation("The authentication connector {Name} is loaded and is {State} (IsEnabled: {IsEnabled}, Rank: {Rank})",
                        authenticatorConnector.Name,
                        authenticatorConnector.IsUp ? "Up" : "Down",
                        authenticatorConnector.Properties.IsEnabled,
                        authenticatorConnector.Properties.Rank);
                }
            }
        }

        /// <summary>
        /// Gets the list of plugins.
        /// </summary>
        public ReadOnlyCollection<IAuthenticatorPlugin> Plugins { get; private set; }

        /// <summary>
        /// Gets the folder in which the authentication plugins are searched for, one subfolder per plugin
        /// </summary>
        public string PluginFolder { get; }

        /// <summary>
        /// Gets a one line description of each plugin folder that could not be loaded
        /// </summary>
        public ReadOnlyCollection<string> LoadErrors { get; }

        /// <summary>
        /// Gets the connectors
        /// </summary>
        public IEnumerable<IAuthenticatorConnector> Connectors
        {
            get
            {
                return
                    this.Plugins.SelectMany(p => p.Connectors)
                        .OrderByDescending(c => c.Properties.Rank);
            }
        }

        /// <summary>
        /// Describes the problems that stop users from logging in with the enabled authentication schemes: the plugins that
        /// could not be loaded, and the absence of an enabled connector when Basic or local JWT authentication is enabled
        /// </summary>
        /// <param name="authenticationConfig">
        /// The <see cref="AuthenticationConfig"/> that states which authentication schemes are enabled
        /// </param>
        /// <returns>
        /// A one line description of each problem, each naming the setting or file to change; empty when there is none
        /// </returns>
        public IEnumerable<string> DescribeProblems(AuthenticationConfig authenticationConfig)
        {
            var problems = new List<string>(this.LoadErrors);

            // Basic authentication and the /login of local JWT authentication check the credentials with the connectors
            var isConnectorRequired = authenticationConfig.BasicAuthenticationConfig.IsEnabled || authenticationConfig.LocalJwtAuthenticationConfig.IsEnabled;

            if (!isConnectorRequired)
            {
                return problems;
            }

            var connectors = this.Plugins.SelectMany(authenticatorPlugin => authenticatorPlugin.Connectors).ToList();

            if (connectors.Count == 0)
            {
                // the load errors already explain why a plugin is missing
                if (this.LoadErrors.Count == 0)
                {
                    problems.Add($"No authentication plugin was found in '{this.PluginFolder}', so nobody can log in with Authentication:Basic or Authentication:LocalJwtBearer. " +
                                 $"Install the CDP4Database plugin in '{Path.Combine(this.PluginFolder, "CDP4Database")}'");
                }

                return problems;
            }

            if (!connectors.Any(connector => connector.Properties.IsEnabled))
            {
                problems.Add($"None of the authentication connectors is enabled ({string.Join(", ", connectors.Select(connector => connector.Name))}), so nobody can log in with Authentication:Basic or Authentication:LocalJwtBearer. " +
                             $"Set IsEnabled to true for a connector in the config.json of its plugin in '{this.PluginFolder}'");
            }

            return problems;
        }

        /// <summary>
        /// Gets a one line reason why a plugin could not be loaded from the exception thrown by the plugin itself, which is
        /// the first one that is not added by reflection or by the dependency injection container
        /// </summary>
        /// <param name="exception">
        /// The exception thrown while loading the plugin
        /// </param>
        /// <returns>
        /// The reason, without a trailing full stop
        /// </returns>
        internal static string GetLoadErrorReason(Exception exception)
        {
            var cause = exception;

            while (cause is TargetInvocationException or DependencyResolutionException && cause.InnerException != null)
            {
                cause = cause.InnerException;
            }

            var reason = cause is FileNotFoundException { FileName: not null } fileNotFoundException && !cause.Message.Contains(fileNotFoundException.FileName, StringComparison.Ordinal)
                ? $"{cause.Message.TrimEnd('.')} ({fileNotFoundException.FileName})"
                : cause.Message;

            return reason.TrimEnd('.', ' ');
        }

        /// <summary>
        /// Retrieves all plugins that inherit the <see cref="IAuthenticatorPlugin"/> interface. Each plugin folder is loaded
        /// on its own, so that a folder that cannot be loaded is reported in the <see cref="LoadErrors"/> and does not stop
        /// the other plugins from loading
        /// </summary>
        /// <returns>The <see cref="List{T}"/> of <see cref="IAuthenticatorPlugin"/> modules</returns>
        private ReadOnlyCollection<IAuthenticatorPlugin> LoadPlugins()
        {
            this.discoveredAssemblies.Clear();
            this.loadErrors.Clear();
            var sw = Stopwatch.StartNew();

            var result = new List<IAuthenticatorPlugin>();

            this.logger.LogInformation("Loading authentication plugins");

            var pluginFolders = Directory.Exists(this.PluginFolder)
                ? Directory.GetDirectories(this.PluginFolder)
                : [];

            // first load the assemblies of all the folders, so that OnAssemblyResolve can resolve the assemblies of
            // one plugin that another plugin depends on
            var assembliesPerFolder = new List<(string PluginFolder, List<Assembly> Assemblies)>();

            foreach (var pluginFolder in pluginFolders)
            {
                try
                {
                    var assemblies = new DirectoryInfo(pluginFolder).GetFiles().Where(file => file.Extension == ".dll")
                        .Select(file => Assembly.LoadFile(file.FullName))
                        .ToList();

                    this.discoveredAssemblies.AddRange(assemblies);
                    assembliesPerFolder.Add((pluginFolder, assemblies));
                }
                catch (Exception ex)
                {
                    this.AddLoadError(pluginFolder, ex);
                }
            }

            foreach (var (pluginFolder, assemblies) in assembliesPerFolder)
            {
                try
                {
                    var builder = new ContainerBuilder();

                    foreach (var assembly in assemblies)
                    {
                        builder.RegisterAssemblyTypes(assembly)
                            .Where(x => typeof(IAuthenticatorPlugin).IsAssignableFrom(x))
                            .AsImplementedInterfaces()
                            .PropertiesAutowired()
                            .SingleInstance();
                    }

                    // not disposed: the container owns the plugins, which live as long as the server
                    var container = builder.Build();

                    var authenticatorPlugins = container.Resolve<IEnumerable<IAuthenticatorPlugin>>().ToList();

                    if (authenticatorPlugins.Count == 0)
                    {
                        this.loadErrors.Add($"The folder '{pluginFolder}' holds no authentication plugin: it has no assembly with an {nameof(IAuthenticatorPlugin)}. Remove the folder, or install the plugin in it");
                        continue;
                    }

                    result.AddRange(authenticatorPlugins);
                }
                catch (Exception ex)
                {
                    this.AddLoadError(pluginFolder, ex);
                }
            }

            if (this.logger.IsEnabled(LogLevel.Information))
            {
                this.logger.LogInformation("Authentication plugins loaded in {ElapsedMilliseconds} [ms]", sw.ElapsedMilliseconds);
            }

            return result.AsReadOnly();
        }

        /// <summary>
        /// Records that a plugin folder could not be loaded, with the stack trace at debug level only
        /// </summary>
        /// <param name="pluginFolder">
        /// The plugin folder
        /// </param>
        /// <param name="exception">
        /// The exception thrown while loading it
        /// </param>
        private void AddLoadError(string pluginFolder, Exception exception)
        {
            this.loadErrors.Add($"The authentication plugin in '{pluginFolder}' could not be loaded: {GetLoadErrorReason(exception)}. Check the assemblies and the config.json in that folder");

            if (this.logger.IsEnabled(LogLevel.Debug))
            {
                this.logger.LogDebug(exception, "The authentication plugin in {PluginFolder} could not be loaded", pluginFolder);
            }
        }

        /// <summary>
        /// Helps resolving assemblies that may be required for loaded plugins
        /// </summary>
        /// <param name="sender">The sender object</param>
        /// <param name="args">The <see cref="ResolveEventArgs"/></param>
        /// <returns>The resolved assemblies, if found</returns>
        private Assembly OnAssemblyResolve(object sender, ResolveEventArgs args)
        {
            return this.discoveredAssemblies.FirstOrDefault(x => x.FullName == args.Name);
        }

        /// <summary>
        /// Performs application-defined tasks associated with freeing, releasing, or resetting unmanaged resources.
        /// </summary>
        public void Dispose()
        {
            AppDomain.CurrentDomain.AssemblyResolve -= this.OnAssemblyResolve;
        }
    }
}
