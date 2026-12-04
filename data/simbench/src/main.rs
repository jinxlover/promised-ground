// How much of this design can one mid-range CPU simulate per tick? No engine, no graphics, no dependencies.
use std::{thread, time::Instant};
const W: usize = 512; const CELL: f32 = 2.0; const MAP: f32 = W as f32 * CELL; // 1 km battlefield, 2 m cells
#[derive(Clone, Copy)] struct A { x: f32, y: f32, vx: f32, vy: f32, side: u8, hp: f32 }
struct Rng(u64); impl Rng { fn f(&mut self) -> f32 { self.0 ^= self.0 << 13; self.0 ^= self.0 >> 7; self.0 ^= self.0 << 17; (self.0 >> 40) as f32 / 16777216.0 } }
fn cell(x: f32, y: f32) -> usize { let cx = ((x / CELL) as usize).min(W - 1); let cy = ((y / CELL) as usize).min(W - 1); cy * W + cx }
fn par<T: Send, F: Fn(usize, &mut [T]) + Sync>(v: &mut [T], n: usize, f: F) { let c = v.len().div_ceil(n).max(1); thread::scope(|s| for (i, ch) in v.chunks_mut(c).enumerate() { let f = &f; s.spawn(move || f(i * c, ch)); }) }
fn main() {
    let cores = thread::available_parallelism().unwrap().get(); let mut r = Rng(88172645463325252); println!("threads available: {cores}");
    let height: Vec<f32> = (0..W * W).map(|i| ((i % W) as f32 * 0.05).sin() * 3.0 + ((i / W) as f32 * 0.07).cos() * 3.0).collect();
    for &(crowd, thinkers) in &[(2000usize, 200usize), (10000, 400), (20000, 400), (50000, 800)] {
        let mut a: Vec<A> = (0..crowd).map(|_| { let s = (r.f() * 2.0) as u8; A { x: if s == 0 { r.f() * MAP * 0.5 } else { MAP * 0.5 + r.f() * MAP * 0.5 }, y: r.f() * MAP, vx: 0.0, vy: 0.0, side: s, hp: 100.0 } }).collect();
        let (mut start, mut order) = (vec![0u32; W * W + 1], vec![0u32; crowd]); let mut score = vec![0f32; thinkers]; let (mut tg, mut tm, mut tt) = (0.0, 0.0, 0.0); let ticks = 100;
        for _ in 0..ticks {
            let t = Instant::now(); start.iter_mut().for_each(|s| *s = 0);
            for p in &a { start[cell(p.x, p.y) + 1] += 1 } for i in 0..W * W { start[i + 1] += start[i] }
            let mut at = start.clone(); for (i, p) in a.iter().enumerate() { let c = cell(p.x, p.y); order[at[c] as usize] = i as u32; at[c] += 1 } tg += t.elapsed().as_secs_f64();
            let t = Instant::now(); let old = a.clone(); // every body: push away from neighbours, follow the flow, strike enemies in reach
            par(&mut a, cores, |base, ch| for (k, p) in ch.iter_mut().enumerate() { let me = (base + k) as u32; let (cx, cy) = ((p.x / CELL) as i32, (p.y / CELL) as i32); let (mut sx, mut sy, mut hit) = (0.0, 0.0, 0.0);
                for oy in -1..=1 { for ox in -1..=1 { let (x, y) = (cx + ox, cy + oy); if x < 0 || y < 0 || x >= W as i32 || y >= W as i32 { continue } let c = y as usize * W + x as usize;
                    for &j in &order[start[c] as usize..start[c + 1] as usize] { if j == me { continue } let q = &old[j as usize]; let (dx, dy) = (p.x - q.x, p.y - q.y); let d2 = dx * dx + dy * dy + 0.01; if d2 < 4.0 { let i = 1.0 / d2; sx += dx * i; sy += dy * i; if q.side != p.side { hit += 0.4 } } } } }
                let dir = if p.side == 0 { 1.0 } else { -1.0 }; let h = height[cell(p.x, p.y)]; p.vx = p.vx * 0.8 + (dir * 3.0 - h * 0.1 + sx) * 0.2; p.vy = p.vy * 0.8 + sy * 0.2; let l = (p.vx * p.vx + p.vy * p.vy).sqrt().max(5.0) / 5.0;
                p.x = (p.x + p.vx / l * 0.05).clamp(0.0, MAP - 0.01); p.y = (p.y + p.vy / l * 0.05).clamp(0.0, MAP - 0.01); p.hp -= hit; if p.hp <= 0.0 { p.hp = 100.0; p.x = if p.side == 0 { 1.0 } else { MAP - 1.0 } } }); tm += t.elapsed().as_secs_f64();
            let t = Instant::now(); let a2 = &a; // thinking soldiers: score 32 spots each, with 12 sight lines of 60 steps over the ground for every spot
            par(&mut score, cores, |base, ch| for (k, s) in ch.iter_mut().enumerate() { let me = &a2[(base + k) % a2.len()]; let mut best = -1e9f32; for spot in 0..32 { let g = spot as f32 * 0.196; let (x0, y0) = (me.x + g.cos() * 12.0, me.y + g.sin() * 12.0); let mut v = 0.0;
                for e in 0..12 { let q = &a2[(base + k * 31 + e * 977 + spot * 13) % a2.len()]; let (mut seen, h0) = (1.0, height[cell(x0.max(0.0), y0.max(0.0))] + 1.5); for st in 1..60 { let f = st as f32 / 60.0; let (x, y) = (x0 + (q.x - x0) * f, y0 + (q.y - y0) * f); if height[cell(x.max(0.0), y.max(0.0))] > h0 + 0.5 { seen = 0.0; break } } v -= seen } if v > best { best = v } } *s = best }); tt += t.elapsed().as_secs_f64();
        }
        let m = |x: f64| x * 1000.0 / ticks as f64; println!("{crowd:>6} bodies + {thinkers} thinkers: grid {:.2} ms, crowd {:.2} ms, thinking {:.2} ms = {:.2} ms a tick", m(tg), m(tm), m(tt), m(tg + tm + tt));
        std::hint::black_box(&score);
    }
    // factory: belts store the gap at the front, not every item; machines count down
    #[derive(Clone, Copy)] struct Belt { gap: f32, items: u16, next: u32 } #[derive(Clone, Copy)] struct Mach { t: u16, inn: u16, out: u16, time: u16 }
    let mut b: Vec<Belt> = (0..20000u32).map(|i| Belt { gap: r.f(), items: 10, next: (i * 7919 + 1) % 20000 }).collect(); let mut m: Vec<Mach> = (0..10000).map(|_| Mach { t: 5, inn: 20, out: 0, time: 10 + (r.f() * 90.0) as u16 }).collect(); let t = Instant::now(); let mut moved = 0u64;
    for _ in 0..1000 { par(&mut b, cores.min(4), |_, ch| for x in ch { if x.gap > 0.0 { x.gap -= 0.1 } else if x.items > 0 { x.gap += 0.25 } }); par(&mut m, cores.min(4), |_, ch| for x in ch { if x.t > 0 { x.t -= 1 } else if x.inn >= 2 && x.out < 50 { x.inn -= 2; x.out += 1; x.t = x.time } else { x.inn += 4; x.out = x.out.saturating_sub(5) } }); moved += b.iter().map(|x| (x.next & 1) as u64).sum::<u64>() }
    println!("factory of 10,000 machines and 20,000 belt runs (200,000 items): {:.3} ms a tick  [{}]", t.elapsed().as_secs_f64(), moved % 10);
}
