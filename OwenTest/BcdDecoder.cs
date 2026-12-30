using System;

namespace SimpleParser
{
    public static class BcdDecoder
    {
        public struct DecodedValue
        {
            public double Value;
            public bool IsNegative;
            public bool Threshold1;
            public bool Threshold2;
            public int DecimalPosition;
            public bool IsValid;
        }

        public static DecodedValue Decode(int reg1, int reg2)
        {
            var result = new DecodedValue { IsValid = false };

            // Собираем 32-битное число: reg1 — старшие 16 бит, reg2 — младшие
            uint raw32 = ((uint)reg1 << 16) | ((uint)reg2 & 0xFFFF);

            byte byte0 = (byte)((raw32 >> 24) & 0xFF); // служебный байт
            byte byte1 = (byte)((raw32 >> 16) & 0xFF);
            byte byte2 = (byte)((raw32 >> 8) & 0xFF);
            byte byte3 = (byte)(raw32 & 0xFF);

            // Байт 0: [знак(1)][пусто(2)][порог1(1)][порог2(1)][decimal_pos(3)]
            result.IsNegative = (byte0 & 0x80) != 0;
            result.Threshold2 = (byte0 & 0x10) != 0;
            result.Threshold1 = (byte0 & 0x08) != 0;
            result.DecimalPosition = byte0 & 0x07; // 3 младших бита

            // Байты 1-3: BCD-цифры (по 2 на байт)
            int[] digits = new int[6];
            try
            {
                digits[0] = GetBcd(byte1, true);  // старшая тетрада байта 1
                digits[1] = GetBcd(byte1, false); // младшая тетрада байта 1
                digits[2] = GetBcd(byte2, true);
                digits[3] = GetBcd(byte2, false);
                digits[4] = GetBcd(byte3, true);
                digits[5] = GetBcd(byte3, false);
            }
            catch
            {
                return result;
            }

            // Собираем число из цифр
            long rawValue = 0;
            foreach (int d in digits)
                rawValue = rawValue * 10 + d;

            // Делим на 10^DecimalPosition
            double value = rawValue / Math.Pow(10, result.DecimalPosition);
            if (result.IsNegative) value = -value;

            result.Value = value;
            result.IsValid = true;
            return result;
        }

        private static int GetBcd(byte b, bool high)
        {
            int nibble = high ? (b >> 4) & 0x0F : b & 0x0F;
            if (nibble > 9)
                throw new InvalidOperationException($"Некорректная BCD-тетрада: {nibble}");
            return nibble;
        }
    }
}