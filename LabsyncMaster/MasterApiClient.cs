using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace LabsyncMaster
{
    public sealed class MasterApiClient
    {
        private static readonly HttpClient Http = new HttpClient
        {
            Timeout = TimeSpan.FromSeconds(20),
        };

        public static string BaseUrl
        {
            get { return MasterConfig.ServerBaseUrl; }
        }

        public async Task<MasterLoginResult> LoginAsync(string username, string password, CancellationToken token)
        {
            try
            {
                var payload = JsonConvert.SerializeObject(new
                {
                    username = (username ?? string.Empty).Trim(),
                    password = password ?? string.Empty,
                });

                using (var request = new HttpRequestMessage(HttpMethod.Post, BuildUrl("api/master/login")))
                {
                    request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
                    request.Content = new StringContent(payload, Encoding.UTF8, "application/json");

                    using (var response = await Http.SendAsync(request, token).ConfigureAwait(false))
                    {
                        var body = await response.Content.ReadAsStringAsync().ConfigureAwait(false);

                        if (!response.IsSuccessStatusCode)
                        {
                            return MasterLoginResult.Failed(ReadError(body, "Sign in failed."));
                        }

                        var login = JsonConvert.DeserializeObject<MasterLoginResponse>(body);
                        if (login == null || string.IsNullOrWhiteSpace(login.Token))
                        {
                            return MasterLoginResult.Failed("The server returned an invalid sign-in response.");
                        }

                        var displayName = login.Teacher?.FullName;
                        if (string.IsNullOrWhiteSpace(displayName))
                        {
                            displayName = login.User?.Name;
                        }
                        if (string.IsNullOrWhiteSpace(displayName))
                        {
                            displayName = username;
                        }

                        return MasterLoginResult.SuccessResult(displayName, login.User?.Username ?? username, login.Token);
                    }
                }
            }
            catch (OperationCanceledException)
            {
                return MasterLoginResult.Failed("Sign in timed out.");
            }
            catch (Exception ex)
            {
                return MasterLoginResult.Failed("Cannot reach the LabSync server: " + ex.Message);
            }
        }

        public async Task<MasterContextResult> GetContextAsync(string token, CancellationToken cancellationToken)
        {
            try
            {
                using (var request = new HttpRequestMessage(HttpMethod.Get, BuildUrl("api/master/context")))
                {
                    request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
                    request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

                    using (var response = await Http.SendAsync(request, cancellationToken).ConfigureAwait(false))
                    {
                        var body = await response.Content.ReadAsStringAsync().ConfigureAwait(false);

                        if (response.StatusCode == System.Net.HttpStatusCode.Unauthorized)
                        {
                            return MasterContextResult.Unauthorized("Your teacher session expired. Sign in again.");
                        }

                        if (!response.IsSuccessStatusCode)
                        {
                            return MasterContextResult.Failed(ReadError(body, "Could not load your schedule."));
                        }

                        var context = JsonConvert.DeserializeObject<TeacherContext>(body);
                        return MasterContextResult.SuccessResult(context ?? new TeacherContext());
                    }
                }
            }
            catch (OperationCanceledException)
            {
                return MasterContextResult.Failed("Loading the schedule timed out.");
            }
            catch (Exception ex)
            {
                return MasterContextResult.Failed("Cannot reach the LabSync server: " + ex.Message);
            }
        }

        public async Task LogoutAsync(string token)
        {
            if (string.IsNullOrWhiteSpace(token))
            {
                return;
            }

            try
            {
                using (var request = new HttpRequestMessage(HttpMethod.Post, BuildUrl("api/master/logout")))
                {
                    request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
                    request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
                    using (var response = await Http.SendAsync(request).ConfigureAwait(false))
                    {
                        await response.Content.ReadAsStringAsync().ConfigureAwait(false);
                    }
                }
            }
            catch
            {
            }
        }

        private static string BuildUrl(string relative)
        {
            return BaseUrl + "/" + relative.TrimStart('/');
        }

        private static string ReadError(string body, string fallback)
        {
            try
            {
                var json = JObject.Parse(body);
                var errors = json["errors"] as JObject;
                var first = errors?.Properties()
                    .SelectMany(p => p.Value is JArray array ? array.Values<string>() : Enumerable.Empty<string>())
                    .FirstOrDefault();

                if (!string.IsNullOrWhiteSpace(first))
                {
                    return first;
                }

                return json.Value<string>("message") ?? fallback;
            }
            catch
            {
                return fallback;
            }
        }
    }

    public sealed class MasterLoginResponse
    {
        [JsonProperty("token")]
        public string Token { get; set; }

        [JsonProperty("user")]
        public MasterApiUser User { get; set; }

        [JsonProperty("teacher")]
        public MasterApiTeacher Teacher { get; set; }
    }

    public sealed class MasterApiUser
    {
        [JsonProperty("name")]
        public string Name { get; set; }

        [JsonProperty("username")]
        public string Username { get; set; }
    }

    public sealed class MasterApiTeacher
    {
        [JsonProperty("full_name")]
        public string FullName { get; set; }
    }

    public sealed class TeacherContext
    {
        [JsonProperty("laboratories")]
        public List<TeacherLaboratory> Laboratories { get; set; } = new List<TeacherLaboratory>();

        public IEnumerable<string> ActiveLaboratoryCodes()
        {
            return Laboratories
                .Where(lab => lab.Active && !string.IsNullOrWhiteSpace(lab.Code))
                .Select(lab => lab.Code.Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase);
        }
    }

    public sealed class TeacherLaboratory
    {
        [JsonProperty("id")]
        public int Id { get; set; }

        [JsonProperty("code")]
        public string Code { get; set; }

        [JsonProperty("name")]
        public string Name { get; set; }

        [JsonProperty("active")]
        public bool Active { get; set; }
    }

    public sealed class MasterLoginResult
    {
        private MasterLoginResult()
        {
        }

        public bool Success { get; private set; }
        public string Error { get; private set; }
        public string DisplayName { get; private set; }
        public string Username { get; private set; }
        public string Token { get; private set; }

        public static MasterLoginResult SuccessResult(string displayName, string username, string token)
        {
            return new MasterLoginResult
            {
                Success = true,
                DisplayName = displayName,
                Username = username,
                Token = token,
            };
        }

        public static MasterLoginResult Failed(string error)
        {
            return new MasterLoginResult { Error = error };
        }
    }

    public sealed class MasterContextResult
    {
        private MasterContextResult()
        {
        }

        public bool Success { get; private set; }
        public bool IsUnauthorized { get; private set; }
        public string Error { get; private set; }
        public TeacherContext Context { get; private set; }

        public static MasterContextResult SuccessResult(TeacherContext context)
        {
            return new MasterContextResult { Success = true, Context = context };
        }

        public static MasterContextResult Failed(string error)
        {
            return new MasterContextResult { Error = error };
        }

        public static MasterContextResult Unauthorized(string error)
        {
            return new MasterContextResult { IsUnauthorized = true, Error = error };
        }
    }
}
