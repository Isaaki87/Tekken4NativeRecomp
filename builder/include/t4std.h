// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Tekken 4 Native Recomp contributors
//
// The few declarations of the C and C++ standard libraries that the translated game code needs, so that it compiles on a
// computer without Visual Studio or the Windows SDK. Declarations only: the functions are already in the engine.
#ifndef T4_BUILDER_STD
#define T4_BUILDER_STD

typedef signed char int8_t;
typedef short int16_t;
typedef int int32_t;
typedef long long int64_t;
typedef unsigned char uint8_t;
typedef unsigned short uint16_t;
typedef unsigned int uint32_t;
typedef unsigned long long uint64_t;
typedef unsigned long long size_t;
typedef long long ptrdiff_t;
typedef long long intptr_t;
typedef unsigned long long uintptr_t;
#define INT8_MIN (-128)
#define INT8_MAX 127
#define INT16_MIN (-32768)
#define INT16_MAX 32767
#define INT32_MIN (-2147483647 - 1)
#define INT32_MAX 2147483647
#define UINT8_MAX 255
#define UINT16_MAX 65535
#define UINT32_MAX 0xffffffffu

extern "C" {
void *__cdecl memcpy(void *, const void *, size_t);
void *__cdecl memmove(void *, const void *, size_t);
void *__cdecl memset(void *, int, size_t);
int __cdecl memcmp(const void *, const void *, size_t);
double __cdecl sqrt(double);
double __cdecl fabs(double);
__declspec(dllimport) float __cdecl sqrtf(float);
__declspec(dllimport) float __cdecl sinf(float);
__declspec(dllimport) float __cdecl expf(float);
__declspec(dllimport) float __cdecl atanf(float);
__declspec(dllimport) float __cdecl atan2f(float, float);
inline float __cdecl fabsf(float x) { return static_cast<float>(fabs(x)); }
}

namespace std {
using ::int8_t; using ::int16_t; using ::int32_t; using ::int64_t;
using ::uint8_t; using ::uint16_t; using ::uint32_t; using ::uint64_t;
using ::size_t; using ::ptrdiff_t; using ::intptr_t; using ::uintptr_t;
using ::memcpy; using ::memmove; using ::memset; using ::memcmp; using ::sqrt; using ::fabs;

inline float sqrt(float x) noexcept { return ::sqrtf(x); }
inline float sin(float x) noexcept { return ::sinf(x); }
inline float exp(float x) noexcept { return ::expf(x); }
inline float atan(float x) noexcept { return ::atanf(x); }
inline float atan2(float y, float x) noexcept { return ::atan2f(y, x); }
inline float fabs(float x) noexcept { return ::fabsf(x); }

template <bool B, class T, class F> struct conditional { using type = T; };
template <class T, class F> struct conditional<false, T, F> { using type = F; };
template <bool B, class T, class F> using conditional_t = typename conditional<B, T, F>::type;
template <class T> struct remove_reference { using type = T; };
template <class T> struct remove_reference<T &> { using type = T; };
template <class T> struct remove_reference<T &&> { using type = T; };
template <class T> inline constexpr bool is_signed_v = T(-1) < T(0);

template <class T> constexpr typename remove_reference<T>::type &&move(T &&t) noexcept {
    return static_cast<typename remove_reference<T>::type &&>(t);
}
template <class T> constexpr void swap(T &a, T &b) noexcept {
    T t = std::move(a);
    a = std::move(b);
    b = std::move(t);
}
template <class T> constexpr const T &max(const T &a, const T &b) noexcept { return a < b ? b : a; }
template <class T> constexpr const T &min(const T &a, const T &b) noexcept { return b < a ? b : a; }
template <class To, class From> constexpr To bit_cast(const From &v) noexcept { return __builtin_bit_cast(To, v); }
template <class T> constexpr int countl_zero(T v) noexcept {
    if (v == 0) return static_cast<int>(sizeof(T) * 8);
    if constexpr (sizeof(T) == 8) return __builtin_clzll(v);
    else return __builtin_clz(static_cast<unsigned>(v)) - static_cast<int>(32 - sizeof(T) * 8);
}
template <class T> struct numeric_limits {
    static constexpr int bits = static_cast<int>(sizeof(T) * 8);
    static constexpr T(min)() noexcept { return is_signed_v<T> ? T(1ull << (bits - 1)) : T(0); }
    static constexpr T(max)() noexcept { return is_signed_v<T> ? T((1ull << (bits - 1)) - 1) : T(~0ull); }
    static constexpr T lowest() noexcept { return (min)(); }
};

// Declared, never defined: the inline functions of vu_ops.hpp that use containers belong to the translator and are never
// emitted in the translated code.
template <class A, class B> struct pair { A first; B second; };
template <class E> class initializer_list {
    const E *b_ = nullptr, *e_ = nullptr;
public:
    constexpr initializer_list() = default;
    constexpr const E *begin() const { return b_; }
    constexpr const E *end() const { return e_; }
};
template <class T> class vector {
public:
    vector(); vector(size_t, const T &); vector(const vector &); vector(vector &&); vector(initializer_list<T>);
    template <class I> vector(I *, I *);
    ~vector();
    vector &operator=(const vector &); vector &operator=(vector &&);
    bool empty() const; size_t size() const; void clear(); void push_back(const T &); void pop_back();
    template <class... U> T &emplace_back(U &&...);
    T &back(); const T &back() const; T &operator[](size_t); const T &operator[](size_t) const;
    T *begin(); T *end(); const T *begin() const; const T *end() const; const T *rbegin() const; const T *rend() const;
    template <class I> void insert(const T *, I, I);
};
template <class I> void sort(I, I);
}  // namespace std
#endif
