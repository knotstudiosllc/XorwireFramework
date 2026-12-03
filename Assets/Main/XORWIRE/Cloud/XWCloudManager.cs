namespace Xorwire.Cloud
{
    using BrainCloud;
    using BrainCloud.Common;

    using Core;

    using Cysharp.Threading.Tasks;

    using Newtonsoft.Json;
    using Newtonsoft.Json.Linq;

    using Photon.Realtime;

    using System;
    using System.Collections.Generic;

    using Xorwire.Network;

    using UnityEngine;

    #if UNITY_EDITOR
    using UnityEditor;
    #endif

    #region Responses

    public static class CloudResponseCodes
    {
        public const int OK = 0;

        public const int NO_SESSION_STATE = 700001;
        public const int CHALLENGE_USED = 700002;
        public const int CHALLENGE_EXPIRED = 700003;
        public const int MISSING_TOKEN = 700004;
        public const int VERIFY_FAILED = 700005;
        public const int NONCE_MISMATCH = 700006;
        public const int APP_NOT_RECOGNIZED = 700007;
        public const int DEVICE_NOT_TRUSTED = 700008;
        public const int DEVICE_BANNED = 700009;
        public const int NOT_ATTESTED = 700010;
        public const int BAD_PARAMS = 700011;
        public const int INTERNAL = 700099;

        public const int CLIENT_NOT_READY = 700101;
        public const int CLIENT_PARSE_FAILED = 700102;
        public const int CLIENT_META_FAILED = 700103;

        public const int TOKEN_EXPIRED = 700012;
        public const int TOKEN_STALE = 700013;
        public const int PACKAGE_MISMATCH = 700014;
        public const int CERT_MISMATCH = 700015;
        public const int VERSION_TOO_OLD = 700016;
        public const int MISSING_DEVICE_ID = 700017;
    }

    public readonly struct CloudResult
    {
        public readonly bool ok;
        public readonly int status;
        public readonly int code;
        public readonly string json;

        private CloudResult(bool ok, int status, int code, string json)
        {
            this.ok = ok;
            this.status = status;
            this.code = code;
            this.json = json;
        }

        public static CloudResult Success(string json) => new(true, 200, CloudResponseCodes.OK, json);
        public static CloudResult Failure(int status, int code, string json) => new(false, status, code, json);
    }

    public class Response
    {
        [JsonProperty("success")] public bool ok;
        public int status;
        public int code;
        public string reason;
        public string message;

        public static T Ok<T>(int status) where T : Response, new()
            => new() { ok = true, status = status, code = CloudResponseCodes.OK };

        public static T Fail<T>(int code, string reason, string message = null, int status = 0) where T : Response, new()
            => new() { ok = false, status = status, code = code, reason = reason, message = message ?? reason };

        public static T Fail<T>(Response from) where T : Response, new()
            => new() { ok = false, status = from.status, code = from.code, reason = from.reason, message = from.message };

        public static T ParseFailed<T>(string message) where T : Response, new()
            => Fail<T>(CloudResponseCodes.CLIENT_PARSE_FAILED, nameof(CloudResponseCodes.CLIENT_PARSE_FAILED), message);

        public static T FromError<T>(CloudResult result) where T : Response, new()
        {
            string reason = null;

            try
            {
                reason = JObject.Parse(result.json).Value<string>("status_message");
            }
            catch (JsonException) { }

            return Fail<T>(result.code, reason, reason ?? result.json, result.status);
        }

        public static T FromScript<T>(CloudResult result) where T : Response, new()
        {
            if (!result.ok) return FromError<T>(result);

            try
            {
                JToken envelope = JObject.Parse(result.json)["data"]?["response"];
                if (envelope == null) return ParseFailed<T>("Script returned no response.");

                T res = envelope.ToObject<T>();
                res.status = result.status;
                res.message ??= res.reason;
                return res;
            }
            catch (JsonException e)
            {
                return ParseFailed<T>(e.Message);
            }
        }
    }

    public class Response<TData> : Response
    {
        public TData data;
    }

    public class Profile
    {
        public string profileId;
        public string playerName;
        public string sessionId;
        public bool newUser;
        public bool isTester;
        public int loginCount;
        public int experienceLevel;
        public Dictionary<string, double> statistics;
    }

    public class LoginData { public Profile profile; public string[] tagRegistry; }
    public class AttestData { public bool attested; public string challenge; public int expiresInMs; }

    public class LoginResponse : Response<LoginData>
    {
        public static LoginResponse FromAuth(CloudResult result, out AttestResponse attest)
        {
            attest = null;
            if (!result.ok) return FromError<LoginResponse>(result);

            try
            {
                JToken body = JObject.Parse(result.json)["data"];
                if (body == null) return ParseFailed<LoginResponse>("Authenticate returned no data.");

                LoginResponse login = Ok<LoginResponse>(result.status);
                login.data = new LoginData { profile = body.ToObject<Profile>(), tagRegistry = body["tagRegistry"]?.ToObject<string[]>() };

                attest = Ok<AttestResponse>(result.status);
                attest.data = body["attest"]?.ToObject<AttestData>();

                return login;
            }
            catch (JsonException e)
            {
                return ParseFailed<LoginResponse>(e.Message);
            }
        }
    }

    public class AttestResponse : Response<AttestData> { }


    public class TagsData { public ulong mask; }

    public class TagsResponse : Response<TagsData> { }

    #region Internal

    public class InternalResponse
    {
        public bool ok;
        public string error;

        public InternalResponse(bool ok, string error)
        {
            this.ok = ok;
            this.error = error;
        }
    }

    public class AuthenticateResponse : InternalResponse
    {
        public string userId;
        public string nonce;
        public string token;

        public AuthenticateResponse(bool ok, string error, string userId = null, string nonce = null, string token = null) : base(ok, error)
        {
            this.userId = userId;
            this.nonce = nonce;
            this.token = token;
        }
    }

    public class IntegrityResponse : InternalResponse
    {
        public string token;

        public IntegrityResponse(bool ok, string error, string token = null) : base(ok, error)
        {
            this.token = token;
        }
    }
    
    #endregion

    #endregion

    public static class XWTags
    {
        public static string[] Registry { get; set; } = Array.Empty<string>();

        public static bool Has(ulong mask, string tag)
        {
            int bit = Array.IndexOf(Registry, tag);
            return bit >= 0 && (mask & (1UL << bit)) != 0;
        }

        public static void Names(ulong mask, List<string> results)
        {
            results.Clear();
            for (int i = 0; i < Registry.Length && i < 64; i++)
                if ((mask & (1UL << i)) != 0) results.Add(Registry[i]);
        }
    }

    public static class XWCloudManager
    {
        public static CloudInstance CI => CloudInstance.Singleton;
        public static BrainCloudWrapper Cloud => CloudInstance.Cloud;
        
        public static string ProfileId => CI.ProfileId;

        public static void Init() => CloudInstance.Init(false);
        public static UniTask<LoginResponse> Login() => CI.Login();

        public static AuthenticationValues GetAuthTokens() => CI.GetAuthTokens();
    }

    [DisallowMultipleComponent]
    public class CloudInstance : MonoSingleton<CloudInstance>
    {
        private BrainCloudWrapper cloudWrapper;
        public static BrainCloudWrapper Cloud => HasSingleton() && Singleton.cloudWrapper != null ? Singleton.cloudWrapper : null;

        public string ProfileId { get; private set; }
        
        private bool loggedIn;
        private bool connected;

        private bool quitting;

        public event StatusUpdate OnLogin = null;
        public event StatusUpdate OnLogout = null;
        public delegate void StatusUpdate();

        #region Scripts

        public const string AttestScript = "user/AttestUser";
        public const string GetTagsScript = "client/GetTags";

        #endregion

        public static void Init(bool attemptLogin = true)
        {
            GameObject obj = new("XWCloudManager");
            CloudInstance instance = obj.AddComponent<CloudInstance>();

            try
            {
                instance.ValidateSelf(); // initialize the singleton
            }
            catch(SingletonDuplicateException<CloudInstance> duplicate)
            {
                XWLogger.LogError($"An instance of {nameof(CloudInstance)} already exists in the scene! Exception: {duplicate.Message}.");
                return;
            }
            catch(Exception e)
            {
                XWLogger.LogError($"Undefined exception caught! Exception: {e.Message}.");
                return;
            }

            instance.cloudWrapper = instance.gameObject.AddComponent<BrainCloudWrapper>();
            BrainCloudWrapper.GAMEOBJECT_BRAINCLOUD = instance.gameObject.name;
            instance.cloudWrapper.Init();

            Application.quitting += instance.Quitting;

            XWLogger.Log("Initialized XWCloudManager!");
        }

        public static UniTask<CloudResult> Call(Action<SuccessCallback, FailureCallback> invoke)
        {
            UniTaskCompletionSource<CloudResult> tcs = new();

            invoke((json, _) => tcs.TrySetResult(CloudResult.Success(json)), (status, code, error, _) => tcs.TrySetResult(CloudResult.Failure(status, code, error)));

            return tcs.Task;
        }

        public static async UniTask<T> Script<T>(string name, object args = null) where T : Response, new()
        {
            BrainCloudWrapper bc = Cloud;
            if (bc == null) return Response.Fail<T>(CloudResponseCodes.CLIENT_NOT_READY, nameof(CloudResponseCodes.CLIENT_NOT_READY));

            string json = JsonConvert.SerializeObject(args ?? new object());
            CloudResult result = await Call((ok, fail) => bc.ScriptService.RunScript(name, json, ok, fail));

            return Response.FromScript<T>(result);
        }

        public async UniTask<LoginResponse> Login()
        {
            if (Cloud == null || !Cloud.Client.IsInitialized()) return Response.Fail<LoginResponse>(CloudResponseCodes.CLIENT_NOT_READY, nameof(CloudResponseCodes.CLIENT_NOT_READY));

            var res = await AuthenticateMeta();
            if(!res.ok) return Response.Fail<LoginResponse>(CloudResponseCodes.CLIENT_META_FAILED, res.error);

            AuthenticationIds ids = new() { externalId = res.userId, authenticationToken = res.nonce, authenticationSubType = "" };
            Dictionary<string, object> extra = new() { { "metaToken", res.token } };
            CloudResult result = await Call((ok, fail) => Cloud.AuthenticateAdvanced(AuthenticationType.Oculus, ids, true, extra, ok, fail));

            LoginResponse login = LoginResponse.FromAuth(result, out AttestResponse challenge);
            if(!login.ok) return login;

            if(challenge?.data == null) return Response.ParseFailed<LoginResponse>("Authenticate returned no response block.");

            string token = null;
            if(!challenge.data.attested)
            {
                var integrityRes = await IntegrityCheck(challenge.data.challenge);
                if(!integrityRes.ok) return Response.Fail<LoginResponse>(CloudResponseCodes.CLIENT_META_FAILED, integrityRes.error);
                if(string.IsNullOrEmpty(integrityRes.token)) return Response.Fail<LoginResponse>(CloudResponseCodes.CLIENT_META_FAILED, "IntegrityCheck failed to return a token!");

                token = integrityRes.token;
            }

            AttestResponse attest = await Script<AttestResponse>(AttestScript, new { token });
            if (!attest.ok)
            {
                Logout(false);
                return Response.Fail<LoginResponse>(attest);
            }

            ProfileId = Cloud.Client.AuthenticationService.ProfileId;
            XWTags.Registry = login.data.tagRegistry ?? Array.Empty<string>();

            loggedIn = true;
            OnLogin?.Invoke();

            XWLogger.Log($"Successfully logged into XWCloud! ProfileId: {ProfileId}");

            return login;
        }

        #region Meta

        public AuthenticationValues GetAuthTokens()
        {
            if (string.IsNullOrEmpty(Cloud.Client.SessionID)) return null;
            var auth = new AuthenticationValues { AuthType = CustomAuthenticationType.Custom };
            auth.AddAuthParameter("sessionId", Cloud.Client.SessionID);
            auth.AddAuthParameter("user", Cloud.Client.AuthenticationService.ProfileId);
            return auth;
        }

        private static UniTask<Oculus.Platform.Message<Oculus.Platform.Models.PlatformInitialize>> InitializePlatform()
        {
            UniTaskCompletionSource<Oculus.Platform.Message<Oculus.Platform.Models.PlatformInitialize>> tcs = new();
            Oculus.Platform.Core.AsyncInitialize().OnComplete(msg => tcs.TrySetResult(msg));
            return tcs.Task;
        }

        private async UniTask<AuthenticateResponse> AuthenticateMeta()
        {
            if (!Oculus.Platform.Core.IsInitialized())
            {
                var initRes = await InitializePlatform();
                if (initRes.IsError) return new(false, initRes.GetError().Message);
            }

            var entitleRes = await Oculus.Platform.Entitlements.IsUserEntitledToApplication();
            if (entitleRes.IsError) return new(false, entitleRes.GetError().Message);

            var userRes = await Oculus.Platform.Users.GetLoggedInUser();
            if (userRes.IsError) return new(false, userRes.GetError().Message);

            var nonceRes = await Oculus.Platform.Users.GetUserProof();
            if (nonceRes.IsError) return new(false, nonceRes.GetError().Message);
            
            string token = "";
            #if UNITY_EDITOR
            if (Oculus.Platform.PlatformSettings.UseStandalonePlatform)
                token = Oculus.Platform.StandalonePlatformSettings.OculusPlatformTestUserAccessToken;
            #else
            var tokenRes = await Oculus.Platform.Users.GetAccessToken();
            if (tokenRes.IsError) return new(false, tokenRes.GetError().Message);
            token = tokenRes.Data;
            #endif

            return new(true, null, userRes.Data.ID.ToString(), nonceRes.Data.Value, token);
        }

        private async UniTask<IntegrityResponse> IntegrityCheck(string challenge)
        {
            var res = await Oculus.Platform.DeviceApplicationIntegrity.GetIntegrityToken(challenge);
            if(res.IsError) return new(false, res.GetError().Message);
            
            return new(true, "success", res.Data);
        }

        #endregion

        public async UniTask<TagsResponse> GetTags(XorwireNetPlayer player)
        {
            TagsResponse res = await Script<TagsResponse>(GetTagsScript, new { targetProfileId = player.Profile });
            return res;
        } 

        private void Quitting() => quitting = true;

        private void OnDestroy()
        {
            Application.quitting -= Quitting;
            BrainCloudWrapper.GAMEOBJECT_BRAINCLOUD = null;

            if (!quitting)
                Logout(false); // why did it get destroyed :( oh well, i kill cloud session
        }

        private void OnApplicationQuit()
        {
            Logout(true); // logout when application explodes and dies.
        }

        private void Logout(bool quit = false)
        {
            OnLogout?.Invoke();

            loggedIn = false;

            if(quit) cloudWrapper.LogoutOnApplicationQuit(true);
            else cloudWrapper.Logout(true);
        }

#if UNITY_EDITOR
        [CustomEditor(typeof(CloudInstance))]
        public class CloudInstanceEditor : Editor
        {
            public override void OnInspectorGUI()
            {
                var cloud = (CloudInstance)target;

                EditorGUILayout.LabelField("Cloud Manager", EditorStyles.boldLabel);

                EditorGUILayout.Space(10);

                EditorGUILayout.LabelField($"Logged In: {cloud.loggedIn}.");
                EditorGUILayout.LabelField($"Connected: {cloud.connected}.");
            }
        }
        #endif
    }   
}