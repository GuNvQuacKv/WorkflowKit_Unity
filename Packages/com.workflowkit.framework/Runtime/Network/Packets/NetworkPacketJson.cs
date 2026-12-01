using System;
using System.Text;
using Unity.Collections;
using UnityEngine;

namespace WorkflowKit.Network
{
    /// <summary>요청과 응답 구조체를 패킷 본문의 UTF-8 JSON으로 변환합니다.</summary>
    public static class NetworkPacketJson
    {
        private static readonly Encoding Utf8 = new UTF8Encoding(false, true);

        /// <summary>직렬화 가능한 구조체의 공개 필드를 JSON 본문으로 씁니다.</summary>
        /// <typeparam name="T">Serializable 특성이 지정된 요청 또는 응답 구조체입니다.</typeparam>
        /// <param name="value">본문의 필드 값입니다.</param>
        /// <returns>공통 ECS 패킷에 보관할 UTF-8 JSON입니다.</returns>
        public static FixedList512Bytes<byte> Encode<T>(in T value) where T : struct
        {
            var bytes = Utf8.GetBytes(JsonUtility.ToJson(value));
            var payload = default(FixedList512Bytes<byte>);
            if (bytes.Length > payload.Capacity)
                throw new ArgumentException("JSON 본문이 패킷에 들어갈 수 있는 크기를 넘었습니다.", nameof(value));
            foreach (byte valueByte in bytes) payload.Add(valueByte);
            return payload;
        }

        /// <summary>패킷의 JSON 객체 본문을 요청 또는 응답 구조체로 읽습니다.</summary>
        /// <typeparam name="T">Serializable 특성이 지정된 대상 구조체입니다.</typeparam>
        /// <param name="payload">수신한 UTF-8 JSON 본문입니다.</param>
        /// <returns>본문에서 읽은 구조체입니다.</returns>
        public static T Decode<T>(in FixedList512Bytes<byte> payload) where T : struct
        {
            Span<byte> bytes = stackalloc byte[payload.Length];
            for (int i = 0; i < bytes.Length; i++) bytes[i] = payload[i];

            var json = Utf8.GetString(bytes).Trim();
            if (json.Length < 2 || json[0] != '{' || json[^1] != '}')
                throw new FormatException("요청과 응답에는 JSON 객체 본문이 필요합니다.");
            return JsonUtility.FromJson<T>(json);
        }
    }
}
