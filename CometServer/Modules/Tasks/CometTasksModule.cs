// --------------------------------------------------------------------------------------------------------------------
// <copyright file="CometTasksModule.cs" company="Starion Group S.A.">
//    Copyright (c) 2015-2024 Starion Group S.A.
// 
//    Author: Sam Gerené, Alex Vorobiev, Alexander van Delft, Nathanael Smiechowski, Antoine Théate
// 
//    This file is part of CDP4-COMET Webservices Community Edition.
//    The CDP4-COMET Web Services Community Edition is the STARION implementation of ECSS-E-TM-10-25 Annex A and Annex C.
//    This is an auto-generated class. Any manual changes to this file will be overwritten!
// 
//    The CDP4-COMET Web Services Community Edition is free software; you can redistribute it and/or
//    modify it under the terms of the GNU Affero General Public
//    License as published by the Free Software Foundation; either
//    version 3 of the License, or (at your option) any later version.
// 
//    The CDP4-COMET Web Services Community Edition is distributed in the hope that it will be useful,
//    but WITHOUT ANY WARRANTY; without even the implied warranty of
//    MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the GNU
//    Lesser General Public License for more details.
// 
//    You should have received a copy of the GNU Affero General Public License
//    along with this program.  If not, see <http://www.gnu.org/licenses/>.
// </copyright>
// --------------------------------------------------------------------------------------------------------------------

namespace CometServer.Modules.Tasks
{
    using System;
    using System.Net;
    using System.Threading.Tasks;

    using Carter.Response;

    using CDP4DalCommon.Protocol.Tasks;

    using CDP4ServicesMessaging.Services.BackgroundMessageProducers;

    using CometServer.Authorization;
    using CometServer.Configuration;
    using CometServer.Exceptions;
    using CometServer.Health;
    using CometServer.Helpers;
    using CometServer.Services;
    using CometServer.Tasks;

    using Microsoft.AspNetCore.Builder;
    using Microsoft.AspNetCore.Http;
    using Microsoft.AspNetCore.Routing;
    using Microsoft.Extensions.Logging;
    using Microsoft.Extensions.Logging.Abstractions;

    /// <summary>
    /// The purpose of the <see cref="CometTasksModule"/> is to expose an EndPoint where users can request the status of
    /// long running tasks, called <see cref="CometTask"/>s
    /// </summary>
    public class CometTasksModule : ApiBase
    {
        /// <summary>
        /// The <see cref="ILogger{CometTasksModule}"/>
        /// </summary>
        private readonly ILogger<CometTasksModule> logger;

        /// <summary>
        /// Initializes a new instance of the <see cref="CometTasksModule"/>
        /// </summary>
        /// <param name="appConfigService">
        /// The (injected) <see cref="IAppConfigService"/>
        /// </param>
        /// <param name="cometHasStartedService">
        /// The (injected) <see cref="ICometHasStartedService"/> that is used to check whether CDP4-COMET is ready to start
        /// acceptng requests
        /// </param>
        /// <param name="tokenGeneratorService">
        /// The (injected) <see cref="ITokenGeneratorService"/> used generate HTTP request tokens
        /// </param>
        /// <param name="loggerFactory">
        /// The (injected) <see cref="ILoggerFactory"/> used to create typed loggers
        /// </param>
        /// <param name="thingsMessageProducer">
        /// The (injected) <see cref="IBackgroundThingsMessageProducer"/> used to schedule things messages to be sent
        /// </param>
        /// <param name="cometTaskService">
        /// The (injected) <see cref="ICometTaskService"/> used to query tasks
        /// </param>
        /// <param name="dataSource">
        ///The (injected) <see cref="IDataSource"/>
        /// </param>
        public CometTasksModule(IAppConfigService appConfigService, ICometHasStartedService cometHasStartedService, ITokenGeneratorService tokenGeneratorService, ILoggerFactory loggerFactory, IBackgroundThingsMessageProducer thingsMessageProducer, ICometTaskService cometTaskService, IDataSource dataSource)
            : base(appConfigService, cometHasStartedService, tokenGeneratorService, loggerFactory, thingsMessageProducer, cometTaskService, dataSource, null)
        {
            this.logger = loggerFactory == null ? NullLogger<CometTasksModule>.Instance : loggerFactory.CreateLogger<CometTasksModule>();
        }

        /// <summary>
        /// Add the routes to the <see cref="IEndpointRouteBuilder"/>
        /// </summary>
        /// <param name="app">
        /// The <see cref="IEndpointRouteBuilder"/> to which the routes are added
        /// </param>
        public override void AddRoutes(IEndpointRouteBuilder app)
        {
            app.MapGet("/tasks",
                    async (HttpRequest req, HttpResponse res, ICredentialsService credentialsService)
                        => await this.QueryTasks(req, res, credentialsService)).RequireAuthorization(ApiBase.AuthenticationSchemes);

            app.MapGet("/tasks/{taskId:guid}",
                async (HttpRequest req, HttpResponse res, ICredentialsService credentialsService, Guid taskId)
                    => await this.QueryTask(req, res, credentialsService, taskId)).RequireAuthorization(ApiBase.AuthenticationSchemes);

            app.MapPost("/tasks/{taskId:guid}",
                async (HttpRequest req, HttpResponse res, ICredentialsService credentialsService, Guid taskId)
                    => await this.CancelTask(req, res, credentialsService, taskId)).RequireAuthorization(ApiBase.AuthenticationSchemes);
        }

        /// <summary>
        /// Queries the <see cref="CometTask"/>s of the authenticated user
        /// </summary>
        /// <param name="req">
        /// The incoming <see cref="HttpRequest"/>
        /// </param>
        /// <param name="res">
        /// The outgoing <see cref="HttpResponse"/>
        /// </param>
        /// <param name="credentialsService">
        /// The service for handling <see cref="Credentials"/>.
        /// </param>
        /// <returns>
        /// an awaitable <see cref="Task"/>
        /// </returns>
        public async Task QueryTasks(HttpRequest req, HttpResponse res, ICredentialsService credentialsService)
        {
            if (!await this.IsServerReadyAsync(res))
            {
                return;
            }

            if (!(req.HttpContext.User.Identity?.IsAuthenticated ?? false))
            {
                res.UpdateWithNotAuthenticatedSettings();
                await res.AsJson("not authenticated");
                return;
            }

            try
            {
                // the same authorization as the POST that created the task, so that the person is resolved in the same
                // way for every authentication scheme: for an external JWT that is from its identifier claim
                await this.AuthorizeAsync(credentialsService, req);

                if (this.logger.IsEnabled(LogLevel.Information))
                {
                    this.logger.LogInformation("retrieving CometTasks for user: {PersonId}", credentialsService.Credentials.Person.Iid);
                }

                var cometTasks = this.CometTaskService.QueryTasks(credentialsService.Credentials.Person.Iid);

                await res.AsJson(cometTasks);
            }
            catch (AuthorizationException)
            {
                this.logger.LogWarning("The GET REQUEST was not authorized for {Identity}", req.HttpContext.User.Identity.Name);

                res.UpdateWithNotAutherizedSettings();
                await res.AsJson("not authorized");
            }
        }

        /// <summary>
        /// Queries a <see cref="CometTask"/> of the authenticated user
        /// </summary>
        /// <param name="req">
        /// The incoming <see cref="HttpRequest"/>
        /// </param>
        /// <param name="res">
        /// The outgoing <see cref="HttpResponse"/>
        /// </param>
        /// <param name="credentialsService">
        /// The service for handling <see cref="Credentials"/>.
        /// </param>
        /// <param name="taskId">
        /// The unique identifier of the requested <see cref="CometTask"/>
        /// </param>
        /// <returns>
        /// an awaitable <see cref="Task"/>
        /// </returns>
        public async Task QueryTask(HttpRequest req, HttpResponse res, ICredentialsService credentialsService, Guid taskId)
        {
            if (!await this.IsServerReadyAsync(res))
            {
                return;
            }

            if (!(req.HttpContext.User.Identity?.IsAuthenticated ?? false))
            {
                res.UpdateWithNotAuthenticatedSettings();
                await res.AsJson("not authenticated");
                return;
            }

            try
            {
                // the same authorization as the POST that created the task, see QueryTasks
                await this.AuthorizeAsync(credentialsService, req);

                if (this.logger.IsEnabled(LogLevel.Information))
                {
                    this.logger.LogInformation("retrieving CometTask {TaskID} for user: {PersonId}", taskId, credentialsService.Credentials.Person.Iid);
                }

                var cometTask = this.CometTaskService.QueryTask(taskId);

                if (cometTask != null && cometTask.Value.Actor == credentialsService.Credentials.Person.Iid)
                {
                    await res.AsJson(cometTask);
                    return;
                }

                res.StatusCode = (int)HttpStatusCode.Forbidden;
            }
            catch (AuthorizationException ex)
            {
                this.logger.LogWarning(ex, "The GET REQUEST was not authorized for {Identity}", req.HttpContext.User.Identity.Name);

                res.UpdateWithNotAutherizedSettings();
                await res.AsJson("not authorized");
            }
        }

        /// <summary>
        /// Cancels the <see cref="CometTask"/>
        /// </summary>
        /// <param name="req">
        /// The incoming <see cref="HttpRequest"/>
        /// </param>
        /// <param name="res">
        /// The outgoing <see cref="HttpResponse"/>
        /// </param>
        /// <param name="credentialsService">
        /// The service for handling <see cref="Credentials"/>.
        /// </param>
        /// <param name="taskId">
        /// The unique identifier of the requested <see cref="CometTask"/>
        /// </param>
        /// <returns>
        /// an awaitable <see cref="Task"/>
        /// </returns>
        public async Task CancelTask(HttpRequest req, HttpResponse res, ICredentialsService credentialsService, Guid taskId)
        {
            if (!await this.IsServerReadyAsync(res))
            {
                return;
            }

            if (!(req.HttpContext.User.Identity?.IsAuthenticated ?? false))
            {
                res.UpdateWithNotAuthenticatedSettings();
                await res.AsJson("not authenticated");
                return;
            }

            res.StatusCode = (int)HttpStatusCode.NotImplemented;
        }
    }
}
