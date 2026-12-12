using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;

namespace GameServer.Utils
{
    public static class CommonUtil 
    {
        public static (string idA, string idB) GetVaildID(string idA, string idB)
        {
            string IDA = string.CompareOrdinal(idA, idB) < 0 ? idA : idB;
            string IDB = string.CompareOrdinal(idA, idB) < 0 ? idB : idA;

            return (IDA, IDB);
        }
    }
}
