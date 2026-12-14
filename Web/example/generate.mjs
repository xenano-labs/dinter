// Original landscape, animation and sound. Run with npm run example.
import { chromium } from "@playwright/test";
import {
  writeFileSync,
  mkdirSync,
  renameSync,
  mkdtempSync,
  rmdirSync,
} from "node:fs";
import { spawn, execFileSync } from "node:child_process";
import { once } from "node:events";
import ffmpeg from "@ffmpeg-installer/ffmpeg";
import { resolve } from "node:path";
const dir = "example/recursos/";
mkdirSync(dir, { recursive: true });
const browser = await chromium.launch();
const page = await browser.newPage();
const frame = async (t) =>
  Buffer.from(
    await page.evaluate((t) => {
      const c = document.createElement("canvas"),
        cover = t === -1;
      c.width = cover ? 2000 : 800;
      c.height = cover ? 740 : 450;
      const g = c.getContext("2d");
      g.scale(c.width / 1000, c.width / 1000);
      const h = cover ? 370 : 562.5,
        x = cover ? 688 : 500,
        y = cover ? 151 : 222,
        r = cover ? 63 : 85;
      let seed = 21;
      function random() {
        seed = (seed * 16807) % 2147483647;
        return seed / 2147483647;
      }
      function fill(s) {
        g.fillStyle = s;
        g.fillRect(0, 0, 1000, h);
      }
      const sky = g.createLinearGradient(0, 0, 0, h);
      ["#091632", "#25325a", "#9b5977", "#fd945d", "#191534"].forEach((v, i) =>
        sky.addColorStop(i / 4, v),
      );
      fill(sky);
      for (let i = 0; i < 1100; i++) {
        const a = random(),
          b = random();
        g.globalAlpha = random() * 0.9;
        g.fillStyle = "#ffefd6";
        g.beginPath();
        g.arc(a * 1000, b * h * 0.69, 0.1 + Math.pow(random(), 6) * 1.1, 0, 7);
        g.fill();
      }
      g.globalAlpha = 1;
      const halo = g.createRadialGradient(x, y, 0, x, y, 300);
      ["#fffbd9", "#ffd89c", "#ff9555aa", "#fd824e37", "#ff735000"].forEach(
        (a, i) => halo.addColorStop([0, 0.21, 0.31, 0.6, 1][i], a),
      );
      fill(halo);
      g.translate(x, y);
      for (let i = 0; i < 2200; i++) {
        g.rotate(random() * 7);
        g.fillStyle = "rgba(255,235,174,.04)";
        g.fillRect(r, 0, Math.pow(random(), 3) * 80, random() * 0.9);
      }
      g.setTransform(c.width / 1000, 0, 0, c.width / 1000, 0, 0);
      function disc(x, y, r, color) {
        g.fillStyle = color;
        g.beginPath();
        g.arc(x, y, r, 0, 2 * Math.PI);
        g.fill();
      }
      g.shadowColor = "#ffad64";
      g.shadowBlur = 24;
      disc(x, y, r + 3, "#fffbd6");
      g.shadowBlur = 0;
      const dx = cover ? 0 : (t - 0.5) * r * 3.6;
      disc(x + dx, y, r, "#101427");
      if (Math.abs(dx) < 9) {
        const star = g.createRadialGradient(
          x - r * 0.74,
          y + r * 0.67,
          0,
          x - r * 0.74,
          y + r * 0.67,
          32,
        );
        star.addColorStop(0, "#ffffed");
        star.addColorStop(0.21, "#ffd57b");
        star.addColorStop(1, "#ffb35a00");
        fill(star);
      }
      for (let i = 0; i < 4; i++) {
        g.fillStyle = ["#a65362", "#62334e", "#302443", "#161932"][i];
        g.beginPath();
        g.moveTo(0, h);
        let z = 0;
        for (let u = 0; u <= 1000; u++) {
          z = z * 0.974 + (random() - 0.5) * 3;
          const v =
            h * (0.68 + i * 0.061) +
            Math.sin(u * 0.014 + i * 3) * 16 +
            Math.sin(u * 0.026 + i) * 9 +
            Math.sin(u * 0.072 + i) * 3 +
            z +
            42 * Math.exp(-Math.pow((x - u) / 130, 2));
          g.lineTo(u, v);
        }
        g.lineTo(1000, h);
        g.fill();
      }
      g.fillStyle = "#0c152b";
      g.beginPath();
      g.moveTo(0, h);
      for (let u = 0; u <= 1000; u++) {
        let v = h - 23 + 14 * Math.cos(u * 0.012);
        g.lineTo(u, v);
        if (random() < 0.15) {
          let size = 4 + random() * 17;
          g.lineTo(u + 3, v - size);
          g.lineTo(u + 6, v);
        }
      }
      g.lineTo(1000, h);
      g.fill();
      if (cover) {
        let shade = g.createLinearGradient(0, 0, 620, 0);
        shade.addColorStop(0, "#08132ae6");
        shade.addColorStop(0.66, "#10162f70");
        shade.addColorStop(1, "#13162f00");
        fill(shade);
        g.strokeStyle = "#ffddb166";
        g.lineWidth = 0.6;
        for (const radius of [108, 139]) {
          g.beginPath();
          g.arc(x, y, radius, Math.PI * 0.15, Math.PI * 2.15);
          g.stroke();
        }
        disc(x + 95, y - 92, 3.8, "#ffdda0");
        g.fillStyle = "#ffdeaa";
        g.font = "600 13px sans-serif";
        g.letterSpacing = "3px";
        g.fillText("CUADERNO DE CAMPO   /   01", 60, 87);
        g.fillStyle = "#fff9eb";
        g.letterSpacing = "1px";
        g.font = "104px Georgia, serif";
        g.fillText("Umbra", 54, 202);
        g.font = "italic 25px Georgia, serif";
        g.fillText("Un viaje por la sombra de la Luna", 60, 250);
        g.fillStyle = "#ffdea6";
        g.fillRect(60, 284, 64, 2);
      }
      let img = g.getImageData(0, 0, c.width, c.height);
      for (let i = 0; i < img.data.length; i += 4) {
        let noise = (random() - 0.5) * 10;
        for (let j = 0; j < 3; j++) img.data[i + j] += noise;
      }
      g.putImageData(img, 0, 0);
      return c.toDataURL("image/jpeg", 0.91).split(",")[1];
    }, t),
    "base64",
  );
try {
  writeFileSync(dir + "umbra.jpg", await frame(-1));
  const proc = spawn(
    ffmpeg.path,
    [
      "-loglevel",
      "error",
      "-y",
      "-f",
      "image2pipe",
      "-framerate",
      "20",
      "-i",
      "-",
      "-an",
      "-vcodec",
      "libx264",
      "-pix_fmt",
      "yuv420p",
      "-crf",
      "20",
      "-movflags",
      "+faststart",
      dir + "transito.mp4",
    ],
    { stdio: ["pipe", "inherit", "inherit"], windowsHide: true },
  );
  const end = once(proc, "exit");
  for (let i = 0; i < 140; i++) {
    if (!proc.stdin.write(await frame(i / 139)))
      await once(proc.stdin, "drain");
  }
  proc.stdin.end();
  if ((await end)[0]) throw Error("FFmpeg");
} finally {
  await browser.close();
}
const n = 24000 * 8,
  buf = Buffer.alloc(44 + 2 * n);
buf.write("RIFF");
buf.writeUInt32LE(buf.length - 8, 4);
buf.write("WAVEfmt ", 8);
buf.writeUInt32LE(16, 16);
buf.writeUInt16LE(1, 20);
buf.writeUInt16LE(1, 22);
buf.writeUInt32LE(24000, 24);
buf.writeUInt32LE(48000, 28);
buf.writeUInt16LE(2, 32);
buf.writeUInt16LE(16, 34);
buf.write("data", 36);
buf.writeUInt32LE(n * 2, 40);
for (let i = 0; i < n; i++) {
  let t = i / 24000,
    val = 0;
  [
    146.83, 220, 293.66, 349.23, 440, 587.33, 880, 698.46, 587.33, 440, 293.66,
  ].forEach((f, j) => {
    let v = t - 0.52 * j;
    if (v > 0)
      val +=
        Math.sin(v * f * 2 * Math.PI) *
        Math.exp(-1.35 * v) *
        (1 - Math.exp(-22 * v));
  });
  buf.writeInt16LE(Math.round(9600 * val * Math.min(1, 8 - t)), 44 + 2 * i);
}
writeFileSync(dir + "sombra.wav", buf);
mkdirSync("artifacts", { recursive: true });
const stage = mkdtempSync("artifacts/umbra-");
const out = resolve(stage, "Umbra.dint");
const cli = "../Tool/bin/Release/net10.0/dinter.dll";
for (const args of [
  ["pack", "example/manifest.json", out],
  ["validate", out],
])
  execFileSync("dotnet", [cli, ...args], { stdio: "inherit" });
renameSync(out, "example/Umbra.dint");
rmdirSync(stage);
