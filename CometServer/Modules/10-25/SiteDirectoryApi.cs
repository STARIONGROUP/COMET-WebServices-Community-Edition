// --------------------------------------------------------------------------------------------------------------------
// <copyright file="SiteDirectoryApi.cs" company="Starion Group S.A.">
//    Copyright (c) 2015-2025 Starion Group S.A.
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

#pragma warning disable S6667
namespace CometServer.Modules
{
    using System;
    using System.Collections.Generic;
    using System.Diagnostics;
    using System.IO;
    using System.Linq;
    using System.Net;
    using System.Security;
    using System.Threading.Tasks;

    using Autofac;

    using Carter.Response;

    using CDP4Common.DTO;
    using CDP4Common.Exceptions;

    using CDP4DalCommon.Protocol.Operations;
    using CDP4DalCommon.Protocol.Tasks;

    using CDP4JsonSerializer;

    using CDP4MessagePackSerializer;

    using CDP4ServicesMessaging.Services.BackgroundMessageProducers;

    using CometServer.Authorization;
    using CometServer.Configuration;
    using CometServer.Exceptions;
    using CometServer.Extensions;
    using CometServer.Health;
    using CometServer.Helpers;
    using CometServer.Services;
    using CometServer.Services.Authorization;
    using CometServer.Services.Operations;
    using CometServer.Services.Protocol;
    using CometServer.Tasks;

    using Microsoft.AspNetCore.Builder;
    using Microsoft.AspNetCore.Http;
    using Microsoft.AspNetCore.Http.Extensions;
    using Microsoft.AspNetCore.Routing;
    using Microsoft.Extensions.Logging;
    using Microsoft.Extensions.Logging.Abstractions;

    using Npgsql;

    /// <summary>
    /// This is an API endpoint class to support interaction with the site directory contained model data
    /// </summary>
    public class SiteDirectoryApi : ApiBase
    {
        /// <summary>
        /// The top container.
        /// </summary>
        private const string TopContainer = "SiteDirectory";

        /// <summary>
        /// A <see cref="ILogger{SiteDirectoryApi}"/> instance
        /// </summary>
        private readonly ILogger<SiteDirectoryApi> logger;

        /// <summary>
        /// The supported get query parameters.
        /// </summary>
        private static readonly string[] SupportedGetQueryParameters =
        [
            QueryParameters.ExtentQuery, 
                QueryParameters.IncludeReferenceDataQuery,
                QueryParameters.IncludeAllContainersQuery, 
                QueryParameters.IncludeFileDataQuery,
                QueryParameters.RevisionNumberQuery, 
                QueryParameters.RevisionFromQuery, 
                QueryParameters.RevisionToQuery
        ];

        /// <summary>
        /// The supported post query parameter.
        /// </summary>
        private static readonly string[] SupportedPostQueryParameter =
        [
            QueryParameters.RevisionNumberQuery, 
                QueryParameters.ExportQuery,
                QueryParameters.WaitTimeQuery
        ];

        /// <summary>
        /// Initializes a new instance of the &lt;see cref="ExchangeFileImportyApi"/&gt;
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
        /// The (injected) <see cref="ICometTaskService"/> used to register and access running <see cref="CometTask"/>s
        /// </param>
        /// <param name="dataSource">
        ///The (injected) <see cref="IDataSource"/> 
        /// </param>
        /// <param name="lifetimeScope">
        /// The (injected) root <see cref="ILifetimeScope"/> from which each POST gets a lifetime scope of its own
        /// </param>
        public SiteDirectoryApi(IAppConfigService appConfigService, ICometHasStartedService cometHasStartedService, ITokenGeneratorService tokenGeneratorService, ILoggerFactory loggerFactory, IBackgroundThingsMessageProducer thingsMessageProducer, ICometTaskService cometTaskService, IDataSource dataSource, ILifetimeScope lifetimeScope)
            : base(appConfigService, cometHasStartedService, tokenGeneratorService, loggerFactory, thingsMessageProducer, cometTaskService, dataSource, lifetimeScope)
        {
            this.logger = loggerFactory == null ? NullLogger<SiteDirectoryApi>.Instance : loggerFactory.CreateLogger<SiteDirectoryApi>();
        }

        /// <summary>
        /// Add the routes to the <see cref="IEndpointRouteBuilder"/>
        /// </summary>
        /// <param name="app">
        /// The <see cref="IEndpointRouteBuilder"/> to which the routes are added
        /// </param>
        public override void AddRoutes(IEndpointRouteBuilder app)
        {
            app.MapGet("SiteDirectory",
                async (HttpRequest req, HttpResponse res, IRequestUtils requestUtils, ICdp4TransactionManager transactionManager, ICredentialsService credentialsService, IHeaderInfoProvider headerInfoProvider, Services.IServiceProvider serviceProvider, IMetaInfoProvider metaInfoProvider, IRevisionService revisionService, IRevisionResolver revisionResolver, ICdp4JsonSerializer jsonSerializer, IMessagePackSerializer messagePackSerializer, IPermissionInstanceFilterService permissionInstanceFilterService) =>
                {
                    if (!await this.IsServerReadyAsync(res))
                    {
                        return;
                    }

                    var identity = req.HttpContext.User.Identity!.Name;
                    
                    try
                    {
                        identity = await this.AuthorizeAsync(credentialsService, req);
                    }
                    catch (AuthorizationException)
                    {
                        this.logger.LogWarning("The GET REQUEST was not authorized for {Identity}", identity);

                        res.UpdateWithNotAutherizedSettings();
                        await res.AsJson("not authorized");
                        return;
                    }

                    await this.GetResponseDataAsync(req, res, requestUtils, transactionManager, credentialsService, headerInfoProvider, serviceProvider, metaInfoProvider, revisionService, revisionResolver, jsonSerializer, messagePackSerializer, permissionInstanceFilterService);
                }).RequireAuthorization(AuthenticationSchemes);

            app.MapGet("SiteDirectory/{*path}",
                async (HttpRequest req, HttpResponse res, IRequestUtils requestUtils, ICdp4TransactionManager transactionManager, ICredentialsService credentialsService, IHeaderInfoProvider headerInfoProvider, Services.IServiceProvider serviceProvider, IMetaInfoProvider metaInfoProvider, IRevisionService revisionService, IRevisionResolver revisionResolver, ICdp4JsonSerializer jsonSerializer, IMessagePackSerializer messagePackSerializer, IPermissionInstanceFilterService permissionInstanceFilterService) =>
                {
                    if (!await this.IsServerReadyAsync(res))
                    {
                        return;
                    }
                    
                    var identity = req.HttpContext.User.Identity!.Name;
                    
                    try
                    {
                        identity = await this.AuthorizeAsync(credentialsService, req);
                    }
                    catch (AuthorizationException)
                    {
                        this.logger.LogWarning("The GET REQUEST was not authorized for {Identity}", identity);

                        res.UpdateWithNotAutherizedSettings();
                        await res.AsJson("not authorized");
                        return;
                    }

                    await this.GetResponseDataAsync(req, res, requestUtils, transactionManager, credentialsService, headerInfoProvider, serviceProvider, metaInfoProvider, revisionService, revisionResolver, jsonSerializer, messagePackSerializer, permissionInstanceFilterService);
                }).RequireAuthorization(AuthenticationSchemes);

            app.MapPost("SiteDirectory/{iid:guid}", this.PostSiteDirectoryAsync).RequireAuthorization(AuthenticationSchemes);
        }

        /// <summary>
        /// Handles a POST request on the SiteDirectory
        /// </summary>
        /// <param name="req">
        /// The <see cref="HttpRequest"/>
        /// </param>
        /// <param name="res">
        /// The <see cref="HttpResponse"/>
        /// </param>
        /// <returns>
        /// an awaitable <see cref="Task"/>
        /// </returns>
        /// <remarks>
        /// The services that handle the POST are resolved from a lifetime scope of the POST, not from the request: a
        /// POST with a waitTime can continue after the request has ended, and the services of the request are disposed
        /// when it ends. See <see cref="ApiBase.HandlePostAsync"/>.
        /// </remarks>
        protected Task PostSiteDirectoryAsync(HttpRequest req, HttpResponse res)
        {
            return this.HandlePostAsync(res, postLifetimeScope => this.PostSiteDirectoryInLifetimeScopeAsync(req, res, postLifetimeScope));
        }

        /// <summary>
        /// Handles a POST request with the services of its <see cref="PostLifetimeScope"/>
        /// </summary>
        /// <param name="req">
        /// The <see cref="HttpRequest"/>
        /// </param>
        /// <param name="res">
        /// The <see cref="HttpResponse"/>
        /// </param>
        /// <param name="postLifetimeScope">
        /// The <see cref="PostLifetimeScope"/> from which the services of the POST are resolved
        /// </param>
        /// <returns>
        /// an awaitable <see cref="Task"/>
        /// </returns>
        private async Task PostSiteDirectoryInLifetimeScopeAsync(HttpRequest req, HttpResponse res, PostLifetimeScope postLifetimeScope)
        {
            var requestUtils = postLifetimeScope.Resolve<IRequestUtils>();
            var transactionManager = postLifetimeScope.Resolve<ICdp4TransactionManager>();
            var credentialsService = postLifetimeScope.Resolve<ICredentialsService>();
            var headerInfoProvider = postLifetimeScope.Resolve<IHeaderInfoProvider>();
            var metaInfoProvider = postLifetimeScope.Resolve<IMetaInfoProvider>();
            var operationProcessor = postLifetimeScope.Resolve<IOperationProcessor>();
            var revisionService = postLifetimeScope.Resolve<IRevisionService>();
            var jsonSerializer = postLifetimeScope.Resolve<ICdp4JsonSerializer>();
            var messagePackSerializer = postLifetimeScope.Resolve<IMessagePackSerializer>();
            var permissionInstanceFilterService = postLifetimeScope.Resolve<IPermissionInstanceFilterService>();
            var modelCreatorManager = postLifetimeScope.Resolve<IModelCreatorManager>();

            var requestToken = this.TokenGeneratorService.GenerateRandomToken();
            var identity = req.HttpContext.User.Identity!.Name;

            try
            {
                identity = await this.AuthorizeAsync(credentialsService, req);
            }
            catch (AuthorizationException)
            {
                this.logger.LogWarning("The {RequestToken} POST REQUEST was not authorized for {Identity}", requestToken, identity);

                res.UpdateWithNotAutherizedSettings();
                await res.AsJson("not authorized");
                return;
            }

            var cometTask = this.CreateAndRegisterCometTask(credentialsService.Credentials.Person.Iid, TopContainer, requestToken);

            PostRequestData postRequestData = null;

            try
            {
                postRequestData = this.ProcessPostRequest(req, requestUtils, metaInfoProvider, jsonSerializer);
            }
            catch (BadRequestException ex)
            {
                this.logger.LogWarning("Request {RequestToken} failed as BadRequest \n {ErrorMessage}", requestToken, ex.Message);

                this.CometTaskService.AddOrUpdateTask(cometTask, finishedAt: DateTime.Now, statusKind: StatusKind.FAILED, error: $"BAD REQUEST - {ex.Message}");

                res.StatusCode = (int)HttpStatusCode.BadRequest;
                await res.AsJson($"exception:{ex.Message}");
                return;
            }
            catch (Exception ex)
            {
                this.logger.LogError("Request {RequestToken} failed as InternalServerError \n {ErrorMessage}", requestToken, ex.Message);

                this.CometTaskService.AddOrUpdateTask(cometTask, finishedAt: DateTime.Now, statusKind: StatusKind.FAILED, error: $"INTERNAL SERVER ERROR - {ex.Message}");

                res.StatusCode = (int)HttpStatusCode.InternalServerError;
                await res.AsJson($"exception:{ex.Message}");
                return;
            }

            if (postRequestData.IsMultiPart)
            {
                this.logger.LogWarning("Request {RequestToken} failed as BadRequest: The SiteDirectory does not support MultiPart POST request", requestToken);

                this.CometTaskService.AddOrUpdateTask(cometTask, finishedAt: DateTime.Now, statusKind: StatusKind.FAILED, error: "BAD REQUEST - The SiteDirectory does not support MultiPart POST request");

                res.StatusCode = (int)HttpStatusCode.BadRequest;
                await res.AsJson("The SiteDirectory does not support MultiPart POST request");
                return;
            }

            Task<PostResult> ProcessAsync(Func<bool> isResponseAwaited) => this.ProcessPostAsync(postRequestData, requestToken, cometTask, requestUtils, transactionManager, credentialsService, operationProcessor, revisionService, jsonSerializer, modelCreatorManager, isResponseAwaited);

            var waitTime = requestUtils.QueryParameters.WaitTime;

            Task WriteResultAsync(PostResult postResult) => this.WritePostResultAsync(postResult, postRequestData, cometTask, waitTime > 0, res, headerInfoProvider, metaInfoProvider, jsonSerializer, messagePackSerializer, permissionInstanceFilterService);

            if (waitTime > 0)
            {
                await this.ProcessPostWithWaitTimeAsync(postLifetimeScope, waitTime, postRequestData, requestToken, cometTask, ProcessAsync, WriteResultAsync, res);
            }
            else
            {
                await WriteResultAsync(await ProcessAsync(() => true));
            }
        }

        /// <summary>
        /// Handles the GET request
        /// </summary>
        /// <param name="httpRequest">
        /// The <see cref="HttpRequest"/> that is being handled
        /// </param>
        /// <param name="httpResponse">
        /// The <see cref="HttpResponse"/> to which the results will be written
        /// </param>
        /// <param name="requestUtils">
        /// The <see cref="IRequestUtils"/> that provides utilities that are valid for the current HttpRequest handling
        /// </param>
        /// <param name="transactionManager">
        /// The <see cref="ICdp4TransactionManager"/> that provides database transaction and connection services
        /// </param>
        /// <param name="credentialsService">
        /// The <see cref="ICredentialsService"/> used to provide authorization and <see cref="Credentials"/>
        /// services while handling a request
        /// </param>
        /// <param name="headerInfoProvider">
        /// The injected <see cref="IHeaderInfoProvider"/> instance used to process HTTP headers
        /// </param>
        /// <param name="serviceProvider">
        /// The <see cref="Services.IServiceProvider"/> that can be used to resolve other services
        /// </param>
        /// <param name="metaInfoProvider">
        /// The <see cref="IMetaInfoProvider"/> used to provide metadata for any kind of <see cref="Thing"/>
        /// </param>
        /// <param name="revisionService">
        /// The <see cref="IRevisionService"/> that supports revision based retrievel of data
        /// </param>
        /// <param name="revisionResolver">
        /// The <see cref="IRevisionResolver"/> used to resolve the revision numbers that belong to the revisionFrom and revisionTo parameters.
        /// </param>
        /// <param name="jsonSerializer">
        /// The <see cref="ICdp4JsonSerializer"/> used to serialize data to JSON
        /// </param>
        /// <param name="messagePackSerializer">
        /// The <see cref="IMessagePackSerializer"/> used to serialize data to MessagePack
        /// </param>
        /// <param name="permissionInstanceFilterService">
        /// The <see cref="IPermissionInstanceFilterService"/> that is used to filter out any <see cref="PersonPermission"/>
        /// and <see cref="ParticipantPermission"/> that is not supported by the requested data-model version
        /// </param>
        /// <returns>
        /// An awaitable <see cref="Task"/>
        /// </returns>
        protected async Task GetResponseDataAsync(HttpRequest httpRequest, HttpResponse httpResponse, IRequestUtils requestUtils, ICdp4TransactionManager transactionManager, ICredentialsService credentialsService, IHeaderInfoProvider headerInfoProvider, Services.IServiceProvider serviceProvider, IMetaInfoProvider metaInfoProvider, IRevisionService revisionService, IRevisionResolver revisionResolver, ICdp4JsonSerializer jsonSerializer, IMessagePackSerializer messagePackSerializer, IPermissionInstanceFilterService permissionInstanceFilterService)
        {
            NpgsqlTransaction transaction = null;

            transactionManager.SetCachedDtoReadEnabled(true);

            var reqsw = Stopwatch.StartNew();
            var requestToken = this.TokenGeneratorService.GenerateRandomToken();

            var contentTypeKind = httpRequest.QueryContentTypeKind();

            if (this.logger.IsEnabled(LogLevel.Information))
            {
                this.logger.LogInformation("{Request}:{RequestToken} - START HTTP REQUEST PROCESSING", httpRequest.QueryNameMethodPath(), requestToken);
            }

            try
            {
                // validate (and set) the supplied query parameters
                HttpRequestHelper.ValidateSupportedQueryParameter(httpRequest.Query, SupportedGetQueryParameters);
                var queryParameters = httpRequest.Query.ToDictionary(kvp => kvp.Key, kvp => (object)kvp.Value.FirstOrDefault());
                requestUtils.QueryParameters = new QueryParameters(queryParameters);

                var fromRevision = requestUtils.QueryParameters.RevisionNumber;

                IReadOnlyList<Thing> things;

                var dbsw = Stopwatch.StartNew();

                if (this.logger.IsEnabled(LogLevel.Debug))
                {
                    this.logger.LogDebug("{Request}:{RequestToken} - Database operations started", httpRequest.QueryNameMethodPath(), requestToken);
                }

                // get prepared data source transaction
                transaction = await transactionManager.SetupTransactionAsync(credentialsService.Credentials);

                if (fromRevision > -1)
                {
                    // gather all Things that are newer then the indicated revision
                    things = (await revisionService.GetAsync(transaction, TopContainer, fromRevision, true)).ToList();
                }
                else if (await revisionResolver.TryResolve(transaction, TopContainer, requestUtils.QueryParameters.RevisionFrom, requestUtils.QueryParameters.RevisionTo) is { IsSuccess: true } resolveResult)
                {
                    var routeSegments = HttpRequestHelper.ParseRouteSegments(httpRequest.Path);

                    var resolvedValues = resolveResult.Value;

                    var iid = routeSegments.Last();

                    if (!Guid.TryParse(iid, out var guid))
                    {
                        httpResponse.StatusCode = (int)HttpStatusCode.BadRequest;
                        await httpResponse.AsJson("The identifier of the object to query was not found or the route is invalid.");
                        return;
                    }

                    things = (await revisionService.GetAsync(transaction, TopContainer, guid, resolvedValues.FromRevision, resolvedValues.ToRevision)).ToList();
                }
                else
                {
                    // gather all Things as indicated by the request URI 
                    var routeSegments = HttpRequestHelper.ParseRouteSegments(httpRequest.Path);

                    things = (await this.GetContainmentResponseAsync(requestUtils, transactionManager, serviceProvider, metaInfoProvider, transaction, TopContainer, routeSegments)).ToList();
                }

                await transaction.CommitAsync();

                if (this.logger.IsEnabled(LogLevel.Debug))
                {
                    this.logger.LogDebug("{Request}:{RequestToken} - Database operations completed in {ElapsedMilliseconds} [ms]", httpRequest.QueryNameMethodPath(), requestToken, dbsw.ElapsedMilliseconds);
                }

                dbsw.Stop();

                if (this.logger.IsEnabled(LogLevel.Information))
                {
                    this.logger.LogInformation("{Request}:{RequestToken} - Return response started", httpRequest.QueryNameMethodPath(), requestToken);
                }

                var version = httpRequest.QueryDataModelVersion();

                switch (contentTypeKind)
                {
                    case ContentTypeKind.JSON:
                        await this.WriteJsonResponseAsync(headerInfoProvider, metaInfoProvider, jsonSerializer, permissionInstanceFilterService, things, version, httpResponse, HttpStatusCode.OK, requestToken);
                        break;
                    case ContentTypeKind.MESSAGEPACK:
                        await this.WriteMessagePackResponseAsync(headerInfoProvider, messagePackSerializer, permissionInstanceFilterService, things, version, httpResponse, HttpStatusCode.OK, requestToken);
                        break;
                }
            }
            catch (SecurityException ex)
            {
                if (transaction != null)
                {
                    await transactionManager.TryRollbackTransaction(transaction);
                }

                this.logger.LogWarning("{Request}:{RequestToken} - Unauthorized request returned after {ElapsedMilliseconds} [ms]", httpRequest.QueryNameMethodPath(), requestToken, reqsw.ElapsedMilliseconds);

                // error handling
                httpResponse.StatusCode = (int)HttpStatusCode.Unauthorized;
                await httpResponse.AsJson($"exception:{ex.Message}");
            }
            catch (ThingNotFoundException ex)
            {
                if (transaction != null)
                {
                    await transactionManager.TryRollbackTransaction(transaction);
                }

                this.logger.LogWarning("{Request}:{RequestToken} - Unauthorized (Thing Not Found) request returned after {ElapsedMilliseconds} [ms]", httpRequest.QueryNameMethodPath(), requestToken, reqsw.ElapsedMilliseconds);

                httpResponse.StatusCode = (int)HttpStatusCode.NotFound;
                await httpResponse.AsJson($"exception:{ex.Message}");
            }
            catch (Exception ex)
            {
                if (transaction != null)
                {
                    await transactionManager.TryRollbackTransaction(transaction);
                }
                
                this.logger.LogError(ex,"{Request}:{RequestToken} - Failed after {ElapsedMilliseconds} [ms]", httpRequest.QueryNameMethodPath(), requestToken, reqsw.ElapsedMilliseconds);

                // error handling
                httpResponse.StatusCode = (int)HttpStatusCode.InternalServerError;
                await httpResponse.AsJson($"exception:{ex.Message}");
            }
            finally
            {
                await transactionManager.TryDisposeTransaction(transaction);

                if (this.logger.IsEnabled(LogLevel.Information))
                {
                    this.logger.LogInformation("{Request}:{RequestToken} - Response returned in {ElapsedMilliseconds} [ms]", httpRequest.QueryNameMethodPath(), requestToken, reqsw.ElapsedMilliseconds);
                }
            }
        }

        /// <summary>
        /// Process the <see cref="HttpRequest"/> and extracts the relevant information into an instance of <see cref="PostRequestData"/>
        /// </summary>
        /// <param name="httpRequest">
        /// The <see cref="HttpRequest"/> that is to be processed
        /// </param>
        /// <param name="requestUtils">
        /// The <see cref="IRequestUtils"/> that provides utilities that are valid for the current HttpRequest handling
        /// </param>
        /// <param name="metaInfoProvider">
        /// The <see cref="IMetaInfoProvider"/> used to provide metadata for any kind of <see cref="Thing"/>
        /// </param>
        /// <param name="jsonSerializer">
        /// The <see cref="ICdp4JsonSerializer"/> used to serialize data to JSOIN
        /// </param>
        /// <returns>
        /// An instance of <see cref="PostRequestData"/>
        /// </returns>
        protected PostRequestData ProcessPostRequest(HttpRequest httpRequest, IRequestUtils requestUtils, IMetaInfoProvider metaInfoProvider, ICdp4JsonSerializer jsonSerializer)
        {
            HttpRequestHelper.ValidateSupportedQueryParameter(httpRequest.Query, SupportedPostQueryParameter);
            var queryParameters = httpRequest.Query.ToDictionary(kvp => kvp.Key, kvp => (object)kvp.Value.FirstOrDefault());
            requestUtils.QueryParameters = new QueryParameters(queryParameters);

            var postRequestData = new PostRequestData
            {
                ContentType = httpRequest.QueryContentTypeKind(),
                MethodPathName = httpRequest.QueryNameMethodPath(),
                Version = httpRequest.QueryDataModelVersion(),
                IsMultiPart = httpRequest.GetMultipartBoundary() != string.Empty
            };

            jsonSerializer.Initialize(metaInfoProvider, postRequestData.Version);

            try
            {
                postRequestData.OperationData = jsonSerializer.Deserialize<PostOperation>(httpRequest.Body);
            }
            catch (Exception e)
            {
                this.logger.LogWarning(e, "The POST message could not be deserialized");

                throw new BadRequestException("The POST message could not be deserialized", e);
            }

            return postRequestData;
        }

        /// <summary>
        /// Processes the POST request. It does not write to the <see cref="HttpResponse"/>: the outcome is returned as a
        /// <see cref="PostResult"/> and recorded in the <paramref name="cometTask"/>
        /// </summary>
        /// <param name="postRequestData">
        /// The <see cref="PostRequestData"/> that is being handled
        /// </param>
        /// <param name="requestToken">
        /// The request token used for log correlation
        /// </param>
        /// <param name="cometTask">
        /// The <see cref="CometTask"/> that is linked to the POST request
        /// </param>
        /// <param name="requestUtils">
        /// The <see cref="IRequestUtils"/> that provides utilities that are valid for the current HttpRequest handling
        /// </param>
        /// <param name="transactionManager">
        /// The <see cref="ICdp4TransactionManager"/> that provides database transaction and connection services
        /// </param>
        /// <param name="credentialsService">
        /// The <see cref="ICredentialsService"/> used to provide authorization and <see cref="Credentials"/>
        /// services while handling a request
        /// </param>
        /// <param name="operationProcessor">
        /// The <see cref="IOperationProcessor"/> used to process the POST operation
        /// </param>
        /// <param name="revisionService">
        /// The <see cref="IRevisionService"/> that supports revision based retrievel of data
        /// </param>
        /// <param name="jsonSerializer">
        /// The <see cref="ICdp4JsonSerializer"/> used to serialize the message about the changed things
        /// </param>
        /// <param name="modelCreatorManager">
        /// The <see cref="IModelCreatorManager"/> used to create an <see cref="EngineeringModel"/>
        /// </param>
        /// <param name="isResponseAwaited">
        /// Tells whether the request is still waiting for the <see cref="PostResult"/>. When it is not, the changes since
        /// the requested revision are not read: they would only be used for the response
        /// </param>
        /// <returns>
        /// The <see cref="PostResult"/>
        /// </returns>
        protected async Task<PostResult> ProcessPostAsync(PostRequestData postRequestData, string requestToken, CometTask cometTask, IRequestUtils requestUtils, ICdp4TransactionManager transactionManager, ICredentialsService credentialsService, IOperationProcessor operationProcessor, IRevisionService revisionService, ICdp4JsonSerializer jsonSerializer, IModelCreatorManager modelCreatorManager, Func<bool> isResponseAwaited)
        {
            NpgsqlTransaction transaction = null;

            // what the steps after the commit need: they are executed after the transaction of the POST has been disposed
            IReadOnlyList<Thing> changedThings = null;
            var actor = Guid.Empty;
            var transactionRevision = 0;
            var isCommitted = false;
            var databaseOperationsMilliseconds = 0L;

            var reqsw = Stopwatch.StartNew();

            if (this.logger.IsEnabled(LogLevel.Information))
            {
                this.logger.LogInformation("{Request}:{RequestToken} - START HTTP REQUEST PROCESSING", postRequestData.MethodPathName.Sanitize(), requestToken);
            }

            try
            {
                var dbsw = Stopwatch.StartNew();

                if (this.logger.IsEnabled(LogLevel.Debug))
                {
                    this.logger.LogDebug("{Request}:{RequestToken} - Database operations started", postRequestData.MethodPathName.Sanitize(), requestToken);
                }

                transaction = await transactionManager.SetupTransactionAsync(credentialsService.Credentials);

                // defer all reference data check until after transaction commit
                await using (var command = new NpgsqlCommand("SET CONSTRAINTS ALL DEFERRED", transaction.Connection, transaction))
                {
                    await command.ExecuteNonQueryAsync();
                }

                // retrieve the revision for this transaction (or get next revision if it does not exist)
                transactionRevision = await revisionService.GetRevisionForTransactionAsync(transaction, TopContainer);

                await operationProcessor.ProcessAsync(postRequestData.OperationData, transaction, TopContainer);

                // save revision-history
                actor = credentialsService.Credentials.Person.Iid;
                changedThings = (await revisionService.SaveRevisionsAsync(transaction, TopContainer, actor, transactionRevision)).ToList();

                if (modelCreatorManager.IsUserTriggerDisable)
                {
                    // the user triggers of a new EngineeringModel were disabled to copy its data. They are enabled again
                    // in this transaction: a model without them is broken, so it must not be committed without them.
                    // A table with pending deferred constraint checks cannot be altered, so the checks are done first;
                    // the commit would do them anyway
                    await using (var command = new NpgsqlCommand("SET CONSTRAINTS ALL IMMEDIATE", transaction.Connection, transaction))
                    {
                        await command.ExecuteNonQueryAsync();
                    }

                    await modelCreatorManager.EnableUserTrigger(transaction);
                }

                // commit the operation + revision-history
                await transaction.CommitAsync();

                // nothing that can throw may follow the commit in this try block: its catch blocks record the POST as failed
                isCommitted = true;
                databaseOperationsMilliseconds = dbsw.ElapsedMilliseconds;
            }
            catch (Cdp4ModelValidationException ex)
            {
                await TryRollbackAsync(transactionManager, transaction);

                this.logger.LogWarning("{Request}:{RequestToken} - Failed after {ElapsedMilliseconds} [ms] \n {ErrorMessage}", postRequestData.MethodPathName.Sanitize(), requestToken, reqsw.ElapsedMilliseconds, ex.Message);

                return this.FailPost(cometTask, HttpStatusCode.BadRequest, ex.Message);
            }
            catch (InvalidOperationException ex)
            {
                await TryRollbackAsync(transactionManager, transaction);

                this.logger.LogWarning("{Request}:{RequestToken} - Failed after {ElapsedMilliseconds} [ms] \n {ErrorMessage}", postRequestData.MethodPathName.Sanitize(), requestToken, reqsw.ElapsedMilliseconds, ex.Message);

                return this.FailPost(cometTask, HttpStatusCode.Forbidden, ex.Message);
            }
            catch (BadRequestException ex)
            {
                await TryRollbackAsync(transactionManager, transaction);

                this.logger.LogWarning("{Request}:{RequestToken} - BadRequest failed after {ElapsedMilliseconds} [ms] \n {ErrorMessage}", postRequestData.MethodPathName.Sanitize(), requestToken, reqsw.ElapsedMilliseconds, ex.Message);

                return this.FailPost(cometTask, HttpStatusCode.BadRequest, ex.Message);
            }
            catch (InvalidDataException ex)
            {
                await TryRollbackAsync(transactionManager, transaction);

                this.logger.LogWarning("{Request}:{RequestToken} - InvalidData failed after {ElapsedMilliseconds} [ms] \n {ErrorMessage}", postRequestData.MethodPathName.Sanitize(), requestToken, reqsw.ElapsedMilliseconds, ex.Message);

                return this.FailPost(cometTask, HttpStatusCode.BadRequest, ex.Message);
            }
            catch (SecurityException ex)
            {
                await TryRollbackAsync(transactionManager, transaction);

                this.logger.LogWarning("{Request}:{RequestToken} - Unauthorized request returned after {ElapsedMilliseconds} [ms]", postRequestData.MethodPathName.Sanitize(), requestToken, reqsw.ElapsedMilliseconds);

                return this.FailPost(cometTask, HttpStatusCode.Unauthorized, ex.Message);
            }
            catch (ThingNotFoundException ex)
            {
                await TryRollbackAsync(transactionManager, transaction);

                this.logger.LogWarning("{Request}:{RequestToken} - Unauthorized (Thing Not Found) request returned after {ElapsedMilliseconds} [ms]", postRequestData.MethodPathName.Sanitize(), requestToken, reqsw.ElapsedMilliseconds);

                // Use Unauthorized as a user is not allowed to see if the thing is not there or a user is not allowed to see it
                return this.FailPost(cometTask, HttpStatusCode.Unauthorized, ex.Message);
            }
            catch (ResolveException ex)
            {
                await TryRollbackAsync(transactionManager, transaction);

                this.logger.LogWarning("{Request}:{RequestToken} - BadRequest (Thing Not Resolved) returned after {ElapsedMilliseconds} [ms]", postRequestData.MethodPathName.Sanitize(), requestToken, reqsw.ElapsedMilliseconds);

                // Use BadRequest as the user is probably creating conflicting changes, or the data has changed server side resulting in a change that is not allowed
                return this.FailPost(cometTask, HttpStatusCode.BadRequest, ex.Message);
            }
            catch (Exception ex)
            {
                await TryRollbackAsync(transactionManager, transaction);

                this.logger.LogError(ex, "{Request}:{RequestToken} - Failed after {ElapsedMilliseconds} [ms]", postRequestData.MethodPathName.Sanitize(), requestToken, reqsw.ElapsedMilliseconds);

                return this.FailPost(cometTask, HttpStatusCode.InternalServerError, ex.Message);
            }
            finally
            {
                await transactionManager.TryDisposeTransaction(transaction);

                // a POST that has been committed is not processed yet: its steps after the commit follow
                if (!isCommitted && this.logger.IsEnabled(LogLevel.Information))
                {
                    this.logger.LogInformation("{Request}:{RequestToken} - Processed in {ElapsedMilliseconds} [ms]", postRequestData.MethodPathName.Sanitize(), requestToken, reqsw.ElapsedMilliseconds);
                }
            }

            // the POST has been applied: nothing that follows may report it as failed, so it is outside the try block
            // whose catch blocks do that
            try
            {
                if (this.logger.IsEnabled(LogLevel.Debug))
                {
                    this.logger.LogDebug("{Request}:{RequestToken} - Database operations completed in {ElapsedMilliseconds} [ms]", postRequestData.MethodPathName.Sanitize(), requestToken, databaseOperationsMilliseconds);
                }

                return await this.CompleteCommittedPostSafelyAsync(() => this.CompleteCommittedPostAsync(postRequestData, requestToken, cometTask, requestUtils, transactionManager, credentialsService.Credentials, revisionService, jsonSerializer, isResponseAwaited, changedThings, actor, transactionRevision), cometTask, transactionRevision, postRequestData, requestToken);
            }
            finally
            {
                if (this.logger.IsEnabled(LogLevel.Information))
                {
                    this.logger.LogInformation("{Request}:{RequestToken} - Processed in {ElapsedMilliseconds} [ms]", postRequestData.MethodPathName.Sanitize(), requestToken, reqsw.ElapsedMilliseconds);
                }
            }
        }

        /// <summary>
        /// Executes the steps of a POST that come after its commit, and records in the <paramref name="cometTask"/> that
        /// the POST succeeded. The POST has been applied by then, so none of these steps makes it fail: a client that is
        /// told that it failed would send it again
        /// </summary>
        /// <param name="postRequestData">
        /// The <see cref="PostRequestData"/> that is being handled
        /// </param>
        /// <param name="requestToken">
        /// The request token used for log correlation
        /// </param>
        /// <param name="cometTask">
        /// The <see cref="CometTask"/> that is linked to the POST request
        /// </param>
        /// <param name="requestUtils">
        /// The <see cref="IRequestUtils"/> that provides utilities that are valid for the current HttpRequest handling
        /// </param>
        /// <param name="transactionManager">
        /// The <see cref="ICdp4TransactionManager"/> that provides database transaction and connection services
        /// </param>
        /// <param name="credentials">
        /// The <see cref="Credentials"/> of the user that sent the POST
        /// </param>
        /// <param name="revisionService">
        /// The <see cref="IRevisionService"/> that supports revision based retrievel of data
        /// </param>
        /// <param name="jsonSerializer">
        /// The <see cref="ICdp4JsonSerializer"/> used to serialize the message about the changed things
        /// </param>
        /// <param name="isResponseAwaited">
        /// Tells whether the request is still waiting for the <see cref="PostResult"/>. When it is not, the changes since
        /// the requested revision are not read: they would only be used for the response
        /// </param>
        /// <param name="changedThings">
        /// The <see cref="Thing"/>s that the POST changed
        /// </param>
        /// <param name="actor">
        /// The unique identifier of the person that sent the POST
        /// </param>
        /// <param name="transactionRevision">
        /// The revision as which the POST has been committed
        /// </param>
        /// <returns>
        /// The <see cref="PostResult"/>
        /// </returns>
        protected async Task<PostResult> CompleteCommittedPostAsync(PostRequestData postRequestData, string requestToken, CometTask cometTask, IRequestUtils requestUtils, ICdp4TransactionManager transactionManager, Credentials credentials, IRevisionService revisionService, ICdp4JsonSerializer jsonSerializer, Func<bool> isResponseAwaited, IReadOnlyList<Thing> changedThings, Guid actor, int transactionRevision)
        {
            // Sends changed things to the AMQP message bus
            await this.TryAfterCommitAsync(() => this.PrepareAndQueueThingsMessageAsync(postRequestData.OperationData, changedThings, actor, jsonSerializer), "queueing the message about the changed things", postRequestData, requestToken);

            this.CometTaskService.AddOrUpdateSuccessfulTask(cometTask, transactionRevision);

            // the changes since a revision are only read for the response: not when nobody waits for it any more
            if (requestUtils.QueryParameters.RevisionNumber == -1 || !isResponseAwaited())
            {
                return PostResult.Success(changedThings);
            }

            // get the latest revision state including revisions that may have happened meanwhile
            var fromRevision = requestUtils.QueryParameters.RevisionNumber;

            Thing[] revisionResponse = null;

            var isRevisionResponseRead = await this.TryAfterCommitAsync(async () =>
            {
                NpgsqlTransaction transaction = null;

                try
                {
                    // use new transaction to include latest database state
                    transaction = await transactionManager.SetupTransactionAsync(credentials);
                    revisionResponse = (await revisionService.GetAsync(transaction, TopContainer, fromRevision, true)).ToArray();
                    await transaction.CommitAsync();
                }
                finally
                {
                    await transactionManager.TryDisposeTransaction(transaction);
                }
            }, "reading the changes since the requested revision", postRequestData, requestToken);

            if (!isRevisionResponseRead)
            {
                // the task stays SUCCEEDED; the response says that the POST has been applied, so that it is not sent again
                return PostResult.CommittedWithoutThings($"The POST has been committed as revision {transactionRevision}, but the changes since revision {fromRevision} could not be read");
            }

            return PostResult.Success(revisionResponse);
        }

        /// <summary>
        /// Get the SiteDirectory containment response from the request path.
        /// </summary>
        /// <param name="requestUtils">
        /// The <see cref="IRequestUtils"/> that provides utilities that are valid for the current HttpRequest handling
        /// </param>
        /// <param name="transactionManager">
        /// The <see cref="ICdp4TransactionManager"/> that provides database transaction and connection services
        /// </param>
        /// <param name="serviceProvider">
        /// The <see cref="Services.IServiceProvider"/> that can be used to resolve other services
        /// </param>
        /// <param name="metaInfoProvider">
        /// The <see cref="IMetaInfoProvider"/> used to provide metadata for any kind of <see cref="Thing"/>
        /// </param>
        /// <param name="transaction">
        /// The current transaction to the database.
        /// </param>
        /// <param name="partition">
        /// The database partition (schema) where the requested resource is stored.
        /// </param>
        /// <param name="routeParams">
        /// The route Parameters.
        /// </param>
        /// <returns>
        /// The list of containment <see cref="Thing"/>.
        /// </returns>
        private async Task<IEnumerable<Thing>> GetContainmentResponseAsync(IRequestUtils requestUtils, ICdp4TransactionManager transactionManager, Services.IServiceProvider serviceProvider, IMetaInfoProvider metaInfoProvider, NpgsqlTransaction transaction, string partition, string[] routeParams)
        {
            var result = new List<Thing>();

            var processor = new ResourceProcessor(transaction, serviceProvider, requestUtils, metaInfoProvider);

            if (routeParams.Length == 1)
            {
                // sitedirectory singleton resource request (IncludeReferenceData is handled in the sitedirectory service logic)

                var things = await processor.GetResourceAsync(TopContainer, partition, null, new RequestSecurityContext { ContainerReadAllowed = true });

                result.AddRange(things);
            }
            else
            {
                var processRequestPathResult = await this.ProcessRequestPathAsync(requestUtils, transactionManager, processor, TopContainer, partition, routeParams);

                result.AddRange(processRequestPathResult.RequestedResources);

                if (processRequestPathResult.ResourcePath.Count > 1 && requestUtils.QueryParameters.IncludeReferenceData)
                {
                    // add reference data information if the resource is a model reference data library
                    if (processRequestPathResult.ResourcePath.Last().GetType() == typeof(ModelReferenceDataLibrary))
                    {
                        foreach (var thing in await CollectReferenceDataLibraryChainAsync(requestUtils, processor, (ModelReferenceDataLibrary)processRequestPathResult.ResourcePath.Last()))
                        {
                            result.Add(thing);
                        }
                    }
                }
            }

            return result;
        }
    }
}
