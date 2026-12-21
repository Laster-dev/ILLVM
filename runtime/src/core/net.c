/*
 * 平台无关的 TCP 网络桥接层（底层走 PAL Winsock，零 CRT，UTF-16 IllvmString <-> UTF-8）。
 */
#include "illvm/pal.h"
#include "illvm/string.h"
#include "illvm/array.h"

int64_t illvm_tcp_connect(IllvmString* host, int32_t port) {
    if (!host || host->length == 0) return -1;
    char* host_u8 = illvm_string_alloc_utf8(host, (int32_t*)0);
    if (!host_u8) return -1;
    int64_t sock = illvm_pal_tcp_connect(host_u8, port);
    illvm_pal_free(host_u8);
    return sock;
}

int32_t illvm_tcp_send_bytes(int64_t sock, IllvmArray* data, int32_t offset, int32_t count) {
    if (!data || offset < 0 || count <= 0 || offset + count > data->length) return 0;
    const uint8_t* ptr = (const uint8_t*)data + sizeof(IllvmArray) + offset;
    return illvm_pal_tcp_send(sock, ptr, count);
}

int32_t illvm_tcp_recv_bytes(int64_t sock, IllvmArray* buffer, int32_t offset, int32_t count) {
    if (!buffer || offset < 0 || count <= 0 || offset + count > buffer->length) return 0;
    uint8_t* ptr = (uint8_t*)buffer + sizeof(IllvmArray) + offset;
    return illvm_pal_tcp_recv(sock, ptr, count);
}

int32_t illvm_tcp_send_string(int64_t sock, IllvmString* text) {
    if (!text || text->length <= 0) return 0;
    int32_t utf8_len = 0;
    char* utf8 = illvm_string_alloc_utf8(text, &utf8_len);
    if (!utf8 || utf8_len <= 0) {
        if (utf8) illvm_pal_free(utf8);
        return 0;
    }
    int32_t sent = illvm_pal_tcp_send(sock, utf8, utf8_len);
    illvm_pal_free(utf8);
    return sent;
}

IllvmString* illvm_tcp_recv_string(int64_t sock, int32_t max_bytes) {
    if (max_bytes <= 0) return illvm_string_alloc(0);
    char* buf = (char*)illvm_pal_alloc((size_t)max_bytes);
    if (!buf) return illvm_string_alloc(0);
    int32_t n = illvm_pal_tcp_recv(sock, buf, max_bytes);
    if (n <= 0) {
        illvm_pal_free(buf);
        return illvm_string_alloc(0);
    }
    IllvmString* res = illvm_string_from_utf8(buf, n);
    illvm_pal_free(buf);
    return res;
}

int32_t illvm_sock_sendto_bytes(int64_t sock, IllvmArray* data, int32_t offset, int32_t count, uint32_t ip_net, int32_t port) {
    if (!data || offset < 0 || count <= 0 || offset + count > data->length) return 0;
    const uint8_t* ptr = (const uint8_t*)data + sizeof(IllvmArray) + offset;
    return illvm_pal_sock_sendto_v4(sock, ptr, count, ip_net, port);
}

int32_t illvm_sock_recvfrom_bytes(int64_t sock, IllvmArray* buf, int32_t offset, int32_t count, uint32_t* out_ip_net, int32_t* out_port) {
    if (!buf || offset < 0 || count <= 0 || offset + count > buf->length) return 0;
    uint8_t* ptr = (uint8_t*)buf + sizeof(IllvmArray) + offset;
    return illvm_pal_sock_recvfrom_v4(sock, ptr, count, out_ip_net, out_port);
}

int32_t illvm_dns_resolve_v4(IllvmString* host, uint32_t* out_ip_net) {
    if (!host || host->length == 0) return 0;
    char* host_u8 = illvm_string_alloc_utf8(host, (int32_t*)0);
    if (!host_u8) return 0;
    int32_t ok = illvm_pal_dns_resolve_v4(host_u8, out_ip_net);
    illvm_pal_free(host_u8);
    return ok;
}

IllvmString* illvm_dns_get_hostname(void) {
    char buf[256];
    if (!illvm_pal_dns_get_hostname(buf, (int32_t)sizeof(buf)))
        return illvm_string_alloc(0);
    return illvm_string_from_utf8(buf, -1);
}
