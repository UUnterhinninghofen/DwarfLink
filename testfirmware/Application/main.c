#include "types.h"
struct Motor motor = { .speed = 1.5f, .pole_pairs = 4, .mode = MODE_RUN, .pid = {1.0f, 0.1f, 0.0f, 0.0f}, .name = "motor0" };
struct Motor motors[2];
volatile uint32_t tick;
int64_t big = -5;
double ratio = 0.25;
bool ready = true;
char letter = 'x';
Led_t led = LED_BLUE;
Pid_t *pid_ptr = &motor.pid;
float *float_ptr;
const uint8_t table[4] = {1, 2, 3, 4};
static uint16_t static_counter = 7;
float grid[3][4];
Raw_t raw_value;
extern uint32_t shared_counter;
void cb(void) { tick++; }
int main(void) {
    static uint32_t local_static = 3;
    motor.active_pid = &motor.pid; motor.callback = cb;
    static_counter++; local_static++; shared_counter++;
    for (;;) { tick++; }
}
void _start(void) { main(); }
