// C++ firmware for the RPC test: the same server, member functions, virtual functions and templates.
#include "dwarflink_rpc.h"
extern "C" { DWARFLINK_RPC_SERVER(rpc); }

namespace app {
struct Shape { int32_t id = 7; virtual int32_t area(int32_t scale) const = 0; int32_t get_id() const; };
struct Named { int32_t tag = 9; virtual int32_t label(int32_t x) { return tag + x; } };
struct Square : Shape, Named {
    int32_t side = 3;
    int32_t area(int32_t scale) const override { return side * side * scale; }
    int32_t label(int32_t x) override { return side * 1000 + tag + x; }
};
__attribute__((noinline)) int32_t Shape::get_id() const { return id; }
template <typename T, int N> struct Buffer { T data[N]; __attribute__((noinline)) T at(int32_t i) const { return data[i]; } };
template <typename T> __attribute__((noinline)) T maximum(T a, T b) { return a > b ? a : b; }
}
app::Square square;
app::Shape *shape = &square;
app::Named *named = &square;
app::Buffer<int16_t, 4> buffer = {{1, -2, 3, -4}};
volatile float keep;

int main()
{
    keep = app::maximum(1.0f, 2.0f) + buffer.at(0) + square.get_id();
    for (;;) dwarflink_rpc_poll(&rpc);
}
extern "C" void __cxa_pure_virtual() { for (;;) {} }
extern "C" { typedef void (*Init)(); extern Init init_array_start[], init_array_end[]; }
extern "C" void start_cpp() { for (Init *i = init_array_start; i != init_array_end; i++) (*i)(); main(); }
extern "C" __attribute__((naked)) void _start()
{
    __asm volatile("ldr r0, =0xE000ED88\n ldr r1, [r0]\n orr r1, r1, #0xF00000\n str r1, [r0]\n dsb\n isb\n bl start_cpp\n");
}
