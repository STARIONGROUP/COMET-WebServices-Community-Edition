// --------------------------------------------------------------------------------------------------------------------
// <copyright file="ICometAuthenticationPluginInjector.cs" company="Starion Group S.A.">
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
    using System.Collections.Generic;
    using System.Collections.ObjectModel;

    using CDP4Authentication;

    using CometServer.Configuration;

    /// <summary>
    /// The <see cref="IAuthenticationPluginInjector"/> of the CDP4-COMET server, which also reports the authentication
    /// plugins that could not be loaded, so that the startup can stop when nobody would be able to log in
    /// </summary>
    public interface ICometAuthenticationPluginInjector : IAuthenticationPluginInjector
    {
        /// <summary>
        /// Gets the folder in which the authentication plugins are searched for, one subfolder per plugin
        /// </summary>
        string PluginFolder { get; }

        /// <summary>
        /// Gets a one line description of each plugin folder that could not be loaded
        /// </summary>
        ReadOnlyCollection<string> LoadErrors { get; }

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
        IEnumerable<string> DescribeProblems(AuthenticationConfig authenticationConfig);
    }
}
