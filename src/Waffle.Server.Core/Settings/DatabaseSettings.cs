namespace Waffle.Server.Core.Settings
{
    using System;

    /// <summary>
    /// Settings: database.
    /// </summary>
    public class DatabaseSettings
    {
        private string _Type = "sqlite";
        private string _Filename = "data/waffle.db";
        private string _Hostname = "localhost";
        private int _Port = 5432;
        private string _Name = "waffle";
        private string? _Username = null;
        private string? _Password = null;
        private int _MaxConnections = 50;

        /// <summary>
        /// <c>sqlite</c> or <c>postgresql</c>. Default sqlite.
        /// </summary>
        public string Type
        {
            get { return _Type; }
            set { _Type = SettingRules.OneOf(value, "database.type", "sqlite", "postgresql"); }
        }

        /// <summary>
        /// SQLite file. Default data/waffle.db.
        /// </summary>
        public string Filename
        {
            get { return _Filename; }
            set { _Filename = SettingRules.Text(value, "database.filename"); }
        }

        /// <summary>
        /// PostgreSQL host. Default localhost.
        /// </summary>
        public string Hostname
        {
            get { return _Hostname; }
            set { _Hostname = SettingRules.Text(value, "database.hostname"); }
        }

        /// <summary>
        /// PostgreSQL port. Minimum 1, maximum 65535. Default 5432.
        /// </summary>
        public int Port
        {
            get { return _Port; }
            set { _Port = Require.Range(value, 1, 65535, "database.port"); }
        }

        /// <summary>
        /// PostgreSQL database. Default waffle.
        /// </summary>
        public string Name
        {
            get { return _Name; }
            set { _Name = SettingRules.Text(value, "database.name"); }
        }

        /// <summary>
        /// PostgreSQL user. Default empty.
        /// </summary>
        public string? Username
        {
            get { return _Username; }
            set { _Username = String.IsNullOrEmpty(value) ? null : Require.MaxLength(value, 1024, "database.username"); }
        }

        /// <summary>
        /// PostgreSQL password. Default empty.
        /// </summary>
        public string? Password
        {
            get { return _Password; }
            set { _Password = String.IsNullOrEmpty(value) ? null : Require.MaxLength(value, 1024, "database.password"); }
        }

        /// <summary>
        /// Whether PostgreSQL must use TLS. Default false.
        /// </summary>
        public bool RequireEncryption { get; set; } = false;

        /// <summary>
        /// Largest number of PostgreSQL connections. Minimum 5, maximum 1000. Default 50.
        /// </summary>
        public int MaxConnections
        {
            get { return _MaxConnections; }
            set { _MaxConnections = Require.Range(value, 5, 1000, "database.maxConnections"); }
        }
    }
}
