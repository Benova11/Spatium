using System;
using UnityEngine;

namespace Spatium.Gameplay.Planning
{
    /// <summary>
    /// A named landing site on a body (planning UX §7.4: the reference site, SW Mare Tranquillitatis 0.7° N 23.5° E, offered on the
    /// Moon's object card), authored as data on <see cref="PlanningSettingsAsset"/>: body id, name, latitude and longitude in degrees.
    /// </summary>
    [Serializable]
    public sealed class NamedLandingSite
    {
        [SerializeField] string _body = "moon";
        [SerializeField] string _name = "SW Mare Tranquillitatis";
        [SerializeField] double _latitudeDegrees = 0.7;
        [SerializeField] double _longitudeDegrees = 23.5;

        /// <summary>The body's id (<c>BodyId</c> value).</summary>
        public string Body => _body;

        public string Name => _name;

        /// <summary>Latitude, rad (body-fixed).</summary>
        public double Latitude => _latitudeDegrees * Math.PI / 180.0;

        /// <summary>Longitude, rad (body-fixed, east positive).</summary>
        public double Longitude => _longitudeDegrees * Math.PI / 180.0;
    }
}
