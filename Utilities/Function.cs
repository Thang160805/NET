using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;

namespace TTTA.Utilities
{
    public class Function
    {
        public static string MD5Hash(string text)
        {
            using (MD5 md5 = MD5.Create())
            {
                byte[] inputBytes = Encoding.ASCII.GetBytes(text);
                byte[] result = md5.ComputeHash(inputBytes);

                StringBuilder strBuilder = new StringBuilder();
                for (int i = 0; i < result.Length; i++)
                    strBuilder.Append(result[i].ToString("x2"));

                return strBuilder.ToString();
            }
        }

        public static string MD5Password(string text)
        {
            string str = MD5Hash(text);
            for (int i = 0; i <= 5; ++i)
                str = MD5Hash(str + str);

            return str;
        }
    }
}
