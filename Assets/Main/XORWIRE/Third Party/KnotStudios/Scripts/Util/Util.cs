using System;
using System.Reflection;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Text.RegularExpressions;

using UnityEngine;
using UnityEngine.Networking;

using Random = UnityEngine.Random;
using System.Linq;
using System.Net.Http;

namespace KnotStudios.Util
{
    using KnotStudios.Compression;

    public static class NumUtil
    {
        #region VectorInt

        public static void ToIntRef(this ref Vector3 vector)
        {
            vector = Vector3Int.RoundToInt(vector);
        }

        public static Vector3Int ToInt(this Vector3 vector)
        {
            return Vector3Int.RoundToInt(vector);
        }

        public static void ToIntRef(this ref Vector2 vector)
        {
            vector = Vector2Int.RoundToInt(vector);
        }

        public static Vector2Int ToInt(this Vector2 vector)
        {
            return Vector2Int.RoundToInt(vector);
        }

        #endregion

        #region Vector

        #region Round

        public static Vector3 Round(this Vector3 vector, int digits = 2)
        {
            float multiplier = Mathf.Pow(10, digits);
            return new Vector3(
                Mathf.Round(vector.x * multiplier) / multiplier,
                Mathf.Round(vector.y * multiplier) / multiplier,
                Mathf.Round(vector.z * multiplier) / multiplier
            );
        }

        public static Vector2 Round(this Vector2 vector, int digits = 2)
        {
            float multiplier = Mathf.Pow(10, digits);
            return new Vector2(
                Mathf.Round(vector.x * multiplier) / multiplier,
                Mathf.Round(vector.y * multiplier) / multiplier
            );
        }

        #region Ref

        public static void RoundRef(this ref Vector3 vector, int digits = 2)
        {
            vector = vector.Round(digits);
        }

        public static void RoundRef(this ref Vector2 vector, int digits = 2)
        {
            vector = vector.Round(digits);
        }

        #endregion

        #endregion

        #region Clamp

        public static Vector3 Clamp(this Vector3 vector, Vector3 min, Vector3 max)
        {
            return new Vector3(
                Mathf.Clamp(vector.x, min.x, max.x),
                Mathf.Clamp(vector.y, min.y, max.y),
                Mathf.Clamp(vector.z, min.z, max.z)
            );
        }

        public static Vector2 Clamp(this Vector2 vector, Vector2 min, Vector2 max)
        {
            return new Vector2(
                Mathf.Clamp(vector.x, min.x, max.x),
                Mathf.Clamp(vector.y, min.y, max.y)
            );
        }

        #region Ref

        public static void ClampRef(this ref Vector3 vector, Vector3 min, Vector3 max)
        {
            vector = vector.Clamp(min, max);
        }

        public static void ClampRef(this ref Vector2 vector, Vector2 min, Vector2 max)
        {
            vector = vector.Clamp(min, max);
        }

        #endregion
        
        #endregion

        #region Variate

        public static Vector3 Variate(this Vector3 vector, Vector3 variation)
        {
            return new Vector3(
                vector.x + Random.Range(-variation.x, variation.x),
                vector.y + Random.Range(-variation.y, variation.y),
                vector.z + Random.Range(-variation.z, variation.z)
            );
        }

        public static Vector2 Variate(this Vector2 vector, Vector2 variation)
        {
            return new Vector2(
                vector.x + Random.Range(-variation.x, variation.x),
                vector.y + Random.Range(-variation.y, variation.y)
            );
        }

        public static Vector3 Variate(this Vector3 vector, float variation)
        {
            return new Vector3(
                vector.x + Random.Range(-variation, variation),
                vector.y + Random.Range(-variation, variation),
                vector.z + Random.Range(-variation, variation)
            );
        }

        public static Vector2 Variate(this Vector2 vector, float variation)
        {
            return new Vector2(
                vector.x + Random.Range(-variation, variation),
                vector.y + Random.Range(-variation, variation)
            );
        }

        #region Ref

        public static void VariateRef(this ref Vector3 vector, Vector3 variation)
        {
            vector = vector.Variate(variation);
        }

        public static void VariateRef(this ref Vector2 vector, Vector2 variation)
        {
            vector = vector.Variate(variation);
        }
        
        public static void VariateRef(this ref Vector3 vector, float variation)
        {
            vector = vector.Variate(variation);
        }

        public static void VariateRef(this ref Vector2 vector, float variation)
        {
            vector = vector.Variate(variation);
        }

        #endregion

        #endregion

        #region Abs

        public static Vector3 Abs(this Vector3 vector)
        {
            return new Vector3(
                Mathf.Abs(vector.x),
                Mathf.Abs(vector.y),
                Mathf.Abs(vector.z)
            );
        }

        public static Vector2 Abs(this Vector2 vector)
        {
            return new Vector2(
                Mathf.Abs(vector.x),
                Mathf.Abs(vector.y)
            );
        }

        #region Ref

        public static void AbsRef(this ref Vector3 vector)
        {
            vector = vector.Abs();
        }

        public static void AbsRef(this ref Vector2 vector)
        {
            vector = vector.Abs();
        }

        #endregion

        #endregion

        #endregion

        #region Quaternion

        public static Vector3Int ToIntEuler(this Quaternion rot)
        {
            return Vector3Int.RoundToInt(rot.eulerAngles);
        }

        public static void ToIntEulerRef(this ref Quaternion rot)
        {
            rot.eulerAngles = Vector3Int.RoundToInt(rot.eulerAngles);
        }

        public static Quaternion FromIntEuler(this Vector3Int euler)
        {
            return Quaternion.Euler(euler);
        }

        #endregion
        
        #region List/Array

        public static bool InRange<T>(this int i, List<T> l)
        {
            return i >= 0 && i < l.Count;
        }

        public static bool InRange<T>(this int i, T[] a)
        {
            return a != null && i >= 0 && i < a.Length;
        }

        public static bool InRange<T>(this List<T> l, int i)
        {
            return i >= 0 && i < l.Count;
        }

        public static bool InRange<T>(this T[] a, int i)
        {
            return a != null && i >= 0 && i < a.Length;
        }

        public static bool InRange<T>(this List<T> l, int i, out T obj)
        {
            obj = default;

            if(l != null && i >= 0 && i < l.Count)
            {
                obj = l[i];
                return true;
            }

            return false;
        }

        public static bool InRange<T>(this T[] a, int i, out T obj)
        {
            obj = default;

            if(a != null && i >= 0 && i < a.Length)
            {
                obj = a[i];
                return true;
            }

            return false;
        }

        public static bool HasValue<T>(this List<T> l, T o, out int i)
        {
            if(l.Contains(o))
            {
                i = l.FindIndex(t => t.Equals(o));
                return true;
            }
            else
            {
                i = -1;
                return false;
            }
        }

        public static bool HasValue<T>(this T[] a, T o, out int i)
        {
            if(a.Contains(o))
            {
                i = Array.IndexOf(a, o);
                return true;
            }
            else
            {
                i = -1;
                return false;
            }
        }

        public static int[] ToIndexArray(this int flags) => Enumerable.Range(0, 32).Where(i => (flags & (1 << i)) != 0).ToArray();
        public static List<int> ToIndexList(this int flags) => Enumerable.Range(0, 32).Where(i => (flags & (1 << i)) != 0).ToList();

        public static List<ShortId> ToShortIdList(this List<ushort> l) => l.ConvertAll(u => (ShortId)u);

        #endregion

        #region Float
        
        public static float Remap(this float value, float from1, float to1, float from2, float to2)
        {
            return (value - from1) / (to1 - from1) * (to2 - from2) + from2;
        }

        public static void RemapRef(this ref float value, float from1, float to1, float from2, float to2)
        {
            value = value.Remap(from1, to1, from2, to2);
        }

        #endregion

        #region Smoothing

        // Freya Homlér's Half-Life lerping method - https://mastodon.social/@acegikmo/111928099302633045.
        // Smooths a float towards a target using the Half-Life method.
        public static float LerpFrimHalfLife(this float source, float target, float halfLife, float deltaTime)
        {
            return Mathf.Lerp(source, target, 1f - Mathf.Pow(2f, -deltaTime / halfLife));
        }

        // Ashley's Smoothing Factor lerping method - https://www.construct.net/en/blogs/ashleys-blog-2/using-lerp-delta-time-924.
        // Smooths a float towards a target using the smoothing factor method.
        public static float LerpFrim(this float source, float target, float smoothing, float deltaTime)
        {
            return Mathf.Lerp(source, target, 1f - Mathf.Pow(smoothing, deltaTime));
        }

        // Rory Driscoll's Decay Constant lerping method - https://www.rorydriscoll.com/2016/03/07/frame-rate-independent-damping-using-lerp.
        // Smooths a float towards a target using a lambda decay constant.
        public static float LerpFrimLambda(this float source, float target, float lambda, float deltaTime)
        {
            return Mathf.Lerp(source, target, 1f - Mathf.Exp(-lambda * deltaTime));
        }

        #endregion
    }

    public static class ColorUtil
    {
        public static string ToHex(this Color color)
        {
            return $"#{Mathf.RoundToInt(color.r * 255):X2}{Mathf.RoundToInt(color.g * 255):X2}{Mathf.RoundToInt(color.b * 255):X2}";
        }
    }

    public static class StringUtil
    {
        public static string Sanitize(this string str)
        {
            if (string.IsNullOrWhiteSpace(str)) return null;
            str = str.Normalize();
            str = Regex.Replace(str, "[^a-zA-Z0-9_]", "");
            str = str.Trim();
            return str;
        }

        public static bool IsNull(this string str) => string.IsNullOrEmpty(str);
        public static string Truncate(this string value, int maxChars = 12) => value == null ? null : value.Length <= maxChars ? value : value[..maxChars] + "...";
    }

    public static class MonoUtil
    {
        #region Component

        public static T NewGOWithComponent<T>(string name = "GameObject") where T : Component
        {
            GameObject go = new(name);
            return go.AddComponent<T>();
        }

        public static void NewGOWithComponent<T>(out T t, string name = "GameObject") where T : Component
        {
            t = NewGOWithComponent<T>(name);
        }

        public static T GetOrAddComponent<T>(this MonoBehaviour mono) where T : Component
        {
            if(mono.TryGetComponent<T>(out var component))
                return component;

            return mono.gameObject.AddComponent<T>();
        }

        public static void GetOrAddComponent<T>(this MonoBehaviour mono, out T type) where T : Component
        {
            if(mono.TryGetComponent<T>(out var t))
                type = t;
            else
                type = mono.gameObject.AddComponent<T>();
        } 

        public static bool TryGetOrAddComponent<T>(this MonoBehaviour mono, out T type) where T : Component
        {
            if(mono.TryGetComponent<T>(out var component))
            {
                type = component;
                return true;
            }

            try
            {
                type = mono.gameObject.AddComponent<T>();
                return true;
            }
            catch
            {
                type = null;
                return false;
            }
        }

        #endregion

        #region Materials

        public static Material GetFromVelocity(Vector3 pos, Vector3 velocity)
        {
            return RayMaterial(pos, velocity.normalized);
        }

        public static Material GetFromContact(this ContactPoint contact, Vector3 pos)
        {
            Vector3 direction = contact.point - pos;
            return RayMaterial(pos, direction.normalized);
        }
        
        public static Material GetMaterialFromHit(this RaycastHit hit)
        {
            if (hit.collider == null)
                return null;

            if (!hit.collider.TryGetComponent<Renderer>(out var renderer))
                return null;

            if (renderer.sharedMaterials.Length == 1)
                return renderer.sharedMaterials[0];

            MeshCollider meshCollider = hit.collider as MeshCollider;
            if (meshCollider == null || meshCollider.sharedMesh == null) return null;

            Mesh mesh = meshCollider.sharedMesh;

            if (!mesh.isReadable)
            {
                Debug.LogWarning($"Mesh '{mesh.name}' is not readable.");
                return null;
            }

            int triangleIndex = hit.triangleIndex;
            int triangleOffset = 0;

            for (int subMesh = 0; subMesh < mesh.subMeshCount; subMesh++)
            {
                // TO DO: Implement a separate instanced script for caching submesh triangle counts.
                int triangleCount = mesh.GetTriangles(subMesh).Length / 3;

                if (triangleIndex >= triangleOffset &&
                    triangleIndex < triangleOffset + triangleCount)
                {
                    Material[] materials = renderer.sharedMaterials;
                    return subMesh < materials.Length
                        ? materials[subMesh]
                        : null;
                }

                triangleOffset += triangleCount;
            }

            return null;
        }

        public static Material RayMaterial(Vector3 origin, Vector3 direction, float maxDistance = 5f, int layerMask = Physics.DefaultRaycastLayers)
        {
            if (Physics.Raycast(origin, direction, out RaycastHit hit, maxDistance, layerMask))
                return hit.GetMaterialFromHit();

            return null;
        }
        #endregion

        #region Singleton
        
        /// <summary>
        /// Ensures a singleton of an instance of a MonoBehaviour.
        /// </summary>
        /// <typeparam name="T">Singelton type.</typeparam>
        /// <param name="singleton">Static singleton reference.</param>
        /// <param name="instance">Instance to check by the singleton reference.</param>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="instance"=> is null.</exception>
        public static void EnsureSingleton<T>(ref T singleton, T instance) where T : MonoBehaviour
        {
            if (instance == null)
                throw new ArgumentNullException(nameof(instance));

            if (singleton == null)
                singleton = instance;
            else if (singleton != instance)
                GameObject.Destroy(instance);
        }

        #endregion
    }

    public static class ReflectionUtil
    {
        #region Properties

        public static object GetPropertyValue(this FieldInfo info, object behaviour)
        {
            object data = info.GetValue(behaviour);
            PropertyInfo prop = info.FieldType.GetProperty("Value");
            if(prop != null)
                return prop.GetValue(data);
            return null;
        }

        #endregion
    }

    public static class MathUtil
    {
        public static class Quaternion
        {
            public static UnityEngine.Quaternion MoveTowards(UnityEngine.Quaternion current, UnityEngine.Quaternion target, float maxDegreesDelta)
            {
                Vector3 currentEuler = current.eulerAngles;
                Vector3 targetEuler  = target.eulerAngles;

                Vector3 delta = new(
                    Mathf.DeltaAngle(currentEuler.x, targetEuler.x),
                    Mathf.DeltaAngle(currentEuler.y, targetEuler.y),
                    Mathf.DeltaAngle(currentEuler.z, targetEuler.z)
                );

                float sqrMagnitude =
                    delta.x * delta.x +
                    delta.y * delta.y +
                    delta.z * delta.z;

                if (sqrMagnitude == 0f ||
                    (maxDegreesDelta >= 0f &&
                    sqrMagnitude <= maxDegreesDelta * maxDegreesDelta))
                {
                    return target;
                }

                float magnitude = Mathf.Sqrt(sqrMagnitude);
                Vector3 step = delta / magnitude * maxDegreesDelta;

                Vector3 resultEuler = currentEuler + step;
                return UnityEngine.Quaternion.Euler(resultEuler);
            }
        }
    }

    public static class WebUtil
    {
        public enum FormType
        {
            POST,
            GET,
            CREATE,
            DELETE,
            HEAD,
            PUT
        }

        public static string HttpVerb(FormType type)
        {
            return type switch
            {
                FormType.POST => UnityWebRequest.kHttpVerbPOST,
                FormType.GET => UnityWebRequest.kHttpVerbGET,
                FormType.CREATE => UnityWebRequest.kHttpVerbCREATE,
                FormType.DELETE => UnityWebRequest.kHttpVerbDELETE,
                FormType.HEAD => UnityWebRequest.kHttpVerbHEAD,
                FormType.PUT => UnityWebRequest.kHttpVerbPUT,
                _ => UnityWebRequest.kHttpVerbGET
            };
        }

        public static async Task<T> Form<T>(string url, FormType type = FormType.POST, (string key, string value)[] headers = null, params (string key, string value)[] fields)
        {
            if (!IsHttpUrl(url))
                throw new ArgumentException("Invalid URL");

            if (type == FormType.GET && fields.Length > 0)
            {
                var sb = new System.Text.StringBuilder(url);
                sb.Append(url.Contains("?") ? "&" : "?");
                
                for (int i = 0; i < fields.Length; i++)
                {
                    if (i > 0) sb.Append("&");
                    sb.Append(UnityWebRequest.EscapeURL(fields[i].key));
                    sb.Append("=");
                    sb.Append(UnityWebRequest.EscapeURL(fields[i].value));
                }
                
                url = sb.ToString();
            }

            using var request = new UnityWebRequest(url, HttpVerb(type));
            
            if (type == FormType.POST || type == FormType.PUT || type == FormType.CREATE)
            {
                var sb = new System.Text.StringBuilder();
                for (int i = 0; i < fields.Length; i++)
                {
                    if (i > 0) sb.Append("&");
                    sb.Append(UnityWebRequest.EscapeURL(fields[i].key));
                    sb.Append("=");
                    sb.Append(UnityWebRequest.EscapeURL(fields[i].value));
                }
                
                request.uploadHandler = new UploadHandlerRaw(
                    System.Text.Encoding.UTF8.GetBytes(sb.ToString())
                );
                request.SetRequestHeader("Content-Type", "application/x-www-form-urlencoded");
            }
            
            request.downloadHandler = new DownloadHandlerBuffer();
            request.SetRequestHeader("Accept", "application/json");

            if (headers != null)
            {
                foreach (var (key, value) in headers)
                    request.SetRequestHeader(key, value);
            }

            var op = request.SendWebRequest();
            while (!op.isDone)
                await Task.Yield();

            if (request.result != UnityWebRequest.Result.Success)
                throw new Exception(
                    $"HTTP {request.responseCode}: {request.error}\n{request.downloadHandler.text}"
                );

            var json = request.downloadHandler.text;
            return JsonUtility.FromJson<T>(json);
        }

        public static async Task<T> FormJson<T>(string url, object body, FormType type = FormType.POST, int[] ignoreStatusCodes = null, (string key, string value)[] headers = null)
        {
            if (!IsHttpUrl(url))
                throw new ArgumentException("Invalid URL");

            using var request = new UnityWebRequest(url, HttpVerb(type));
            
            string jsonBody = JsonUtility.ToJson(body);
            request.uploadHandler = new UploadHandlerRaw(
                System.Text.Encoding.UTF8.GetBytes(jsonBody)
            );
            request.SetRequestHeader("Content-Type", "application/json");
            request.downloadHandler = new DownloadHandlerBuffer();
            request.SetRequestHeader("Accept", "application/json");

            if (headers != null)
            {
                foreach (var (key, value) in headers)
                    request.SetRequestHeader(key, value);
            }

            var op = request.SendWebRequest();
            while (!op.isDone)
                await Task.Yield();

            if (request.result != UnityWebRequest.Result.Success)
            {
                if(ignoreStatusCodes == null || !ignoreStatusCodes.Contains((int)request.responseCode))
                {
                    throw new Exception(
                        $"HTTP {request.responseCode}: {request.error}\n{request.downloadHandler.text}"
                    );
                } 
            }

            var json = request.downloadHandler.text;
            return JsonUtility.FromJson<T>(json);
        }

        public static bool IsHttpUrl(string url)
        {
            if (!Uri.TryCreate(url, UriKind.Absolute, out var uri)) return false;
            return uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps;
        }
    }

    public static class HttpUtil
    {
        private static readonly HttpClient client = new();

        public enum FormType
        {
            POST,
            GET,
            CREATE,
            DELETE,
            HEAD,
            PUT
        }

        private static HttpMethod HttpVerb(FormType type)
        {
            return type switch
            {
                FormType.POST => HttpMethod.Post,
                FormType.GET => HttpMethod.Get,
                FormType.CREATE => new HttpMethod("CREATE"),
                FormType.DELETE => HttpMethod.Delete,
                FormType.HEAD => HttpMethod.Head,
                FormType.PUT => HttpMethod.Put,
                _ => HttpMethod.Get
            };
        }

        public static async Task<T> Form<T>(string url, FormType type = FormType.POST, (string key, string value)[] headers = null, params (string key, string value)[] fields)
        {
            if(!IsHttpUrl(url))
                throw new ArgumentException("Invalid URL");

            if(type == FormType.GET && fields.Length > 0)
            {
                var qs = string.Join("&", fields.Select(f => $"{Uri.EscapeDataString(f.key)}={Uri.EscapeDataString(f.value)}"));
                
                url += url.Contains("?") ? $"&{qs}" : $"?{qs}";
            }

            using var request = new HttpRequestMessage(HttpVerb(type), url);

            if(type is FormType.POST or FormType.PUT or FormType.CREATE)
            {
                var content = new FormUrlEncodedContent(fields.Select(f => new KeyValuePair<string, string>(f.key, f.value)));
                request.Content = content;
            }

            request.Headers.Accept.Add(new System.Net.Http.Headers.MediaTypeWithQualityHeaderValue("application/json"));

            if(headers != null)
            {
                foreach(var (key, value) in headers)
                    request.Headers.TryAddWithoutValidation(key, value);
            }

            var response = await client.SendAsync(request);

            if(!response.IsSuccessStatusCode)
                throw new Exception($"HTTP {(int)response.StatusCode}: {response.ReasonPhrase}\n{await response.Content.ReadAsStringAsync()}");

            var json = await response.Content.ReadAsStringAsync();
            return JsonUtility.FromJson<T>(json);
        }

        public static async Task<T> FormJson<T>(string url, object body, FormType type = FormType.POST, int[] ignoreStatusCodes = null, (string key, string value)[] headers = null)
        {
            if(!IsHttpUrl(url))
                throw new ArgumentException("Invalid URL");

            using var request = new HttpRequestMessage(HttpVerb(type), url);

            string jsonBody = body != null ? JsonUtility.ToJson(body) : null;
            if (jsonBody != null && type is FormType.POST or FormType.PUT or FormType.CREATE)
                request.Content = new StringContent(jsonBody, System.Text.Encoding.UTF8, "application/json");
            request.Headers.Accept.Add(new System.Net.Http.Headers.MediaTypeWithQualityHeaderValue("application/json"));

            if(headers != null)
            {
                foreach(var (key, value) in headers)
                    request.Headers.TryAddWithoutValidation(key, value);
            }

            var response = await client.SendAsync(request);

            if(!response.IsSuccessStatusCode)
            {
                if(ignoreStatusCodes == null || !ignoreStatusCodes.Contains((int)response.StatusCode))
                {
                    throw new Exception($"HTTP {(int)response.StatusCode}: {response.ReasonPhrase}\n{await response.Content.ReadAsStringAsync()}");
                }
            }

            var json = await response.Content.ReadAsStringAsync();
            return JsonUtility.FromJson<T>(json);
        }

        public static bool IsHttpUrl(string url)
        {
            if (!Uri.TryCreate(url, UriKind.Absolute, out var uri)) return false;
            return uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps;
        }
    }
}