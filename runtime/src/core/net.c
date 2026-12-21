/*
 * 平台无关的 TCP 网络桥接层（底层走 PAL Winsock，零 CRT）。
 */
#include "illvm/pal.h"
#include "illvm/string.h"
#include "illvm/array.h"

int64_t illvm_tcp_connect(IllvmString* host, int32_t port) {
    if (!host || host->length == 0) return -1;
    return illvm_pal_tcp_connect(host->data, port);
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
    return illvm_pal_tcp_send(sock, text->data, text->length);
}

IllvmString* illvm_tcp_recv_string(int64_t sock, int32_t max_bytes) {
    if (max_bytes <= 0) return illvm_string_alloc(0);
    IllvmString* res = illvm_string_alloc(max_bytes);
    int32_t n = illvm_pal_tcp_recv(sock, res->data, max_bytes);
    if (n <= 0) {
        res->length = 0;
        res->data[0] = '\0';
        return res;
    }
    res->length = n;
    res->data[n] = '\0';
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
    return illvm_pal_dns_resolve_v4(host->data, out_ip_net);
}

IllvmString* illvm_dns_get_hostname(void) {
    char buf[256];
    if (!illvm_pal_dns_get_hostname(buf, (int32_t)sizeof(buf)))
        return illvm_string_alloc(0);
    int32_t len = 0;
    while (buf[len] && len < 255) len++;
    IllvmString* res = illvm_string_alloc(len);
    for (int32_t i = 0; i < len; i++) res->data[i] = buf[i];
    return res;
}
