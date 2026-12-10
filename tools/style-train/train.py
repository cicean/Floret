"""Train a small fast-neural-style network for the Cuphead neural picture and export it to ONNX.

Contract with the app (Assets/Scripts/NeuralStylizer.cs): input 1 x 3 x H x W float, RGB 0..255;
output the same shape, RGB 0..255. The 0..255 scaling is inside the model. H x W is fixed at export.

    python train.py --style style.png --content D:/coco/train2017 --out cuphead_small.onnx
Needs: torch, torchvision (VGG16 weights are downloaded on first run), pillow, onnx.
"""
import argparse, glob, os, random
import torch, torch.nn as nn, torch.nn.functional as F
from PIL import Image
from torchvision import models, transforms

class Conv(nn.Module):
    def __init__(s, i, o, k, st=1, act=True):
        super().__init__()
        s.c = nn.Conv2d(i, o, k, st, k // 2, padding_mode="reflect")
        s.n = nn.InstanceNorm2d(o, affine=True)
        s.act = act
    def forward(s, x):
        x = s.n(s.c(x))
        return F.relu(x) if s.act else x

class Res(nn.Module):
    def __init__(s, c):
        super().__init__(); s.a = Conv(c, c, 3); s.b = Conv(c, c, 3, act=False)
    def forward(s, x): return x + s.b(s.a(x))

class Up(nn.Module):
    def __init__(s, i, o):
        super().__init__(); s.c = Conv(i, o, 3)
    def forward(s, x): return s.c(F.interpolate(x, scale_factor=2, mode="nearest"))

class Net(nn.Module):
    """Small Johnson-style transformer. width 16 and 3 residual blocks keep it near 0.1 GFLOPs at 160 x 160."""
    def __init__(s, w=16, res=3):
        super().__init__()
        s.body = nn.Sequential(Conv(3, w, 9), Conv(w, 2 * w, 3, 2), Conv(2 * w, 4 * w, 3, 2),
                               *[Res(4 * w) for _ in range(res)], Up(4 * w, 2 * w), Up(2 * w, w),
                               nn.Conv2d(w, 3, 9, 1, 4, padding_mode="reflect"))
    def forward(s, x255):
        return (s.body(x255 / 255.0) * 127.5 + 127.5).clamp(0, 255)   # 0..255 in and out

MEAN = torch.tensor([0.485, 0.456, 0.406]).view(1, 3, 1, 1)
STD = torch.tensor([0.229, 0.224, 0.225]).view(1, 3, 1, 1)

class VGG(nn.Module):
    def __init__(s):
        super().__init__()
        f = models.vgg16(weights=models.VGG16_Weights.IMAGENET1K_V1).features.eval()
        s.parts = nn.ModuleList([f[:4], f[4:9], f[9:16], f[16:23]])   # relu1_2 relu2_2 relu3_3 relu4_3
        for p in s.parameters(): p.requires_grad = False
    def forward(s, x255, mean, std):
        x, out = (x255 / 255.0 - mean) / std, []
        for p in s.parts:
            x = p(x); out.append(x)
        return out

def gram(f):
    b, c, h, w = f.shape
    f = f.view(b, c, h * w)
    return f.bmm(f.transpose(1, 2)) / (c * h * w)

def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--style", required=True); ap.add_argument("--content", required=True)
    ap.add_argument("--out", default="cuphead_small.onnx")
    ap.add_argument("--size", type=int, default=160, help="fixed export size (multiple of 4); the app squeezes the 4:3 picture into it")
    ap.add_argument("--width", type=int, default=16); ap.add_argument("--res", type=int, default=3)
    ap.add_argument("--iters", type=int, default=20000); ap.add_argument("--batch", type=int, default=8)
    ap.add_argument("--lr", type=float, default=2e-3)
    ap.add_argument("--content-weight", type=float, default=1.0)
    ap.add_argument("--style-weight", type=float, default=1e5)
    a = ap.parse_args()
    dev = "cuda" if torch.cuda.is_available() else "cpu"
    mean, std = MEAN.to(dev), STD.to(dev)
    files = glob.glob(os.path.join(a.content, "*.jpg")) + glob.glob(os.path.join(a.content, "*.png"))
    assert files, "no content images found"
    tf = transforms.Compose([transforms.Resize(int(a.size * 1.2)), transforms.RandomCrop(a.size), transforms.ToTensor(), transforms.Lambda(lambda t: t * 255)])
    st = transforms.Compose([transforms.Resize(max(a.size * 2, 320)), transforms.ToTensor(), transforms.Lambda(lambda t: t * 255)])
    style = st(Image.open(a.style).convert("RGB")).unsqueeze(0).to(dev)
    vgg = VGG().to(dev)
    with torch.no_grad():
        sg = [gram(f) for f in vgg(style, mean, std)]
    net = Net(a.width, a.res).to(dev)
    print("parameters:", sum(p.numel() for p in net.parameters()))
    opt = torch.optim.Adam(net.parameters(), lr=a.lr)
    sched = torch.optim.lr_scheduler.CosineAnnealingLR(opt, a.iters)
    for it in range(1, a.iters + 1):
        batch = torch.stack([tf(Image.open(random.choice(files)).convert("RGB")) for _ in range(a.batch)]).to(dev)
        out = net(batch)
        fo, fc = vgg(out, mean, std), vgg(batch, mean, std)
        lc = F.mse_loss(fo[1], fc[1])
        ls = sum(F.mse_loss(gram(f), g.expand(f.shape[0], -1, -1)) for f, g in zip(fo, sg))
        loss = a.content_weight * lc + a.style_weight * ls
        opt.zero_grad(); loss.backward(); opt.step(); sched.step()
        if it % 100 == 0: print(f"{it}/{a.iters} content {lc.item():.4f} style {ls.item():.6f}")
        if it % 2000 == 0 or it == a.iters:
            net.eval()
            torch.onnx.export(net.cpu(), torch.zeros(1, 3, a.size, a.size) + 128, a.out, opset_version=13,
                              input_names=["input"], output_names=["output"])
            net.to(dev).train()
            print("exported", a.out)

if __name__ == "__main__":
    main()
