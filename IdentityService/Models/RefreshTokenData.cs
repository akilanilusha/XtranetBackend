using System;
using System.Collections.Generic;
using System.Security.Claims;

namespace IdentityService.Models
{
    public class RefreshTokenData
    {
        public DateTime CreationTime { get; set; }
        public int Lifetime { get; set; }
        public string ClientId { get; set; }
        public string SubjectId { get; set; }
        public string SessionId { get; set; }
        public SerializableTokenData TokenData { get; set; }
    }

    public class SerializableTokenData
    {
        public string Issuer { get; set; }
        public List<string> Audiences { get; set; }
        public List<SerializableClaim> Claims { get; set; }
        public int AccessTokenType { get; set; }
    }

    public class SerializableClaim
    {
        public string Type { get; set; }
        public string Value { get; set; }
        public string ValueType { get; set; }
        public SerializableClaim()
        {
        }
        public SerializableClaim(Claim claim)
        {
            Type = claim.Type;
            Value = claim.Value;
            ValueType = claim.ValueType;
        }

        public Claim ToClaim()
        {
            return new Claim(Type, Value, ValueType);
        }
    }
}