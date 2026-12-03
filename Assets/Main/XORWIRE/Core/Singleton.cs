using System;
using System.Runtime.CompilerServices;
using Fusion;
using UnityEngine;

namespace Core
{
    public class SimulationSingleton<T> : SimulationBehaviour where T : SimulationBehaviour
    {
        public static T Singleton { get; private set; }
        
        protected void ValidateSelf()
        {
            if (Singleton != null)
            {
                Destroy(gameObject);
                throw new SingletonDuplicateException<T>();
            }

            Singleton = this as T;
        }

        protected static bool HasSingleton([CallerMemberName] string callerName = null, bool throwError = true)
        {
            if(Singleton == null)
            {
                if(throwError) XWLogger.LogError($"Failed to call {callerName} as the class does not have a Singleton present!", typeof(T).Name);
                return false;
            }

            return true;
        }
    }

    public class MonoSingleton<T> : MonoBehaviour where T : MonoBehaviour
    {
        public static T Singleton { get; private set; }
        
        protected void ValidateSelf()
        {
            if (Singleton != null)
            {
                Destroy(gameObject);
                throw new SingletonDuplicateException<T>();
            }

            Singleton = this as T;
        }

        protected static bool HasSingleton([CallerMemberName] string callerName = null, bool throwError = false)
        {
            if(Singleton == null)
            {
                XWLogger.LogError($"Failed to call {callerName} as the class does not have a Singleton present!");
                return false;
            }

            return true;
        }
    }
    
    public class SingletonDuplicateException<T> : Exception where T : class
    {
        public SingletonDuplicateException()
        {
            XWLogger.LogError($"Class {typeof(T).Name} had duplicate instance!");
        }
    }
}