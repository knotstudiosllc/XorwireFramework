using System;
using System.Collections;
using System.Collections.Generic;

namespace KnotStudios.Algorithms
{
    public readonly struct Fibonacci : IEnumerable<int>
    {
        private readonly int _count;

        public Fibonacci(int c)
        {
            _count = Math.Max(0, c);
        }

        public int this[int i] => Calc(i);

        public static int Calc(int n)
        {
            if(n <= 1)
                return n;
            
            int a = 0;
            int b = 1;

            for(int i = 2; i <= n; i++)
            {
                int t = a + b;
                a = b;
                b = t;
            }
            
            return b;
        }

        public IEnumerator<int> GetEnumerator()
        {
            int a = 0;
            int b = 1;

            for (int i = 0; i < _count; i++)
            {
                yield return i switch
                {
                    0 => 0,
                    1 => 1,
                    _ => b
                };

                int temp = a + b;
                a = b;
                b = temp;
            }
        }

        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

        public static implicit operator int(Fibonacci f) => Calc(f._count);
    }
}