using System;
using System.Collections;
using System.Text;
using Floor.Simulation;
using UnityEngine;
using UnityEngine.Networking;

namespace Floor.Network
{
    // One session per tower. Call with a trusted server origin supplied by the
    // build, never one read from a save. Credentials stay in memory.
    public sealed class TowerClient
    {
        readonly string url, bearer;
        public TowerClient(Uri origin, string token)
        {
            if (origin == null || !origin.IsAbsoluteUri || origin.Scheme != "https" ||
                origin.UserInfo != "" || origin.Query != "" || origin.Fragment != "" || origin.AbsolutePath != "/")
                throw new ArgumentException("Expected an HTTPS origin");
            if (token == null || token.Length != 64 || !System.Text.RegularExpressions.Regex.IsMatch(token, "^[a-f0-9]{64}$"))
                throw new ArgumentException("Invalid tower credential");
            url = new Uri(origin, "/v1/save").AbsoluteUri;
            bearer = "Bearer " + token;
        }

        public IEnumerator Fetch(int minimumRevision, Action<long, Snapshot, Tower> done)
            => Exchange(null, minimumRevision, done);

        public IEnumerator Save(Tower tower, int expectedRevision, Action<long, Snapshot, Tower> done)
            => Exchange(TowerTransfer.Capture(tower, expectedRevision), expectedRevision + 1, done);

        // Only a successful response supplies a candidate. On 409, fetch the
        // latest and ask the player. On 429 or transport error, retain local play.
        IEnumerator Exchange(Checkpoint sent, int minimumRevision, Action<long, Snapshot, Tower> done)
        {
            using var request = new UnityWebRequest(url, sent == null ? "GET" : "PUT");
            request.redirectLimit = 0;
            request.timeout = 10;
            request.downloadHandler = new DownloadHandlerBuffer();
            if (sent != null)
            {
                request.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(JsonUtility.ToJson(sent)));
                request.SetRequestHeader("Content-Type", "application/json");
            }
            request.SetRequestHeader("Authorization", bearer);
            yield return request.SendWebRequest();
            long status = request.responseCode;
            if (status != 200) { done(status, null, null); yield break; }
            if (request.result != UnityWebRequest.Result.Success || request.downloadedBytes > TowerTransfer.Limit)
            { done(0, null, null); yield break; }
            Snapshot received;
            Tower candidate;
            try
            {
                received = JsonUtility.FromJson<Snapshot>(request.downloadHandler.text);
                candidate = TowerTransfer.Resume(received, minimumRevision);
                if (sent != null && (received.revision != minimumRevision || received.save != sent.save ||
                    received.catchupMinutes != 0)) throw new FormatException();
            }
            catch (Exception e) when (e is FormatException || e is ArgumentException)
            { done(0, null, null); yield break; }
            done(200, received, candidate);
        }
    }
}
