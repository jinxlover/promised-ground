# v02-frames (v0.2, Step 1 of PERFORMANCE_FIXES.md)

Status: in progress.

- Two frames in flight: GpuContext has two frame slots (command buffers, fences), the swapchain one acquire semaphore per slot.
- Every buffer the processor writes goes through `Gfx/UploadBuffer.cs`: written in the PC's memory, copied to the card at the submit.
