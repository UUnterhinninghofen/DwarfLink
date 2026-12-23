/* The second unit: names and types that also exist in main.c, and static locals in nested blocks. */
#include <stdio.h>
#include "types.h"

/* Not the "Local" of any other file, and a file-static variable with a name of main.c. */
struct Local { double average; int64_t sum; };
static struct Local local = { 2.5, -7 };
static int32_t counter = 2000;
enum Big { BIG_LOW = -1, BIG_HIGH = 40000 };
enum Big big = BIG_HIGH;
Mode_t last_mode = MODE_IDLE;

void sensors_step(void)
{
    static int32_t state = 1;
    counter--;
    local.sum--;
    if (counter % 2 != 0) {
        static int32_t state = 50;
        state++;
    }
    state++;
    last_mode = device.mode;
}

int sensors_check(void)
{
    if (counter == -2 && local.average == 0.125 && local.sum == 9 && big == BIG_LOW)
        return 0;
    puts("wrong: sensors.c");
    return 1;
}

void sensors_report(void)
{
    REPORT("sensors.counter", counter);
    REPORT("sensors.local", local);
    REPORT("sensors.local.sum", local.sum);
    REPORT("sensors.big", big);
}
