"""Prepare and train YOLO models from samples labeled in the EPL OpenCV workbench."""

from __future__ import annotations

import argparse
import random
import shutil
from pathlib import Path

IMAGE_SUFFIXES = {".png", ".jpg", ".jpeg", ".bmp", ".tif", ".tiff"}


def image_files(directory: Path) -> list[Path]:
	return sorted(path for path in directory.iterdir() if path.is_file() and path.suffix.lower() in IMAGE_SUFFIXES)


def split_files(files: list[Path], validation: float, rng: random.Random) -> tuple[list[Path], list[Path]]:
	shuffled = files.copy()
	rng.shuffle(shuffled)
	if len(shuffled) < 2:
		raise ValueError(f"每个类别至少需要 2 张图片才能划分训练集和验证集：{files[0].parent if files else '空类别'}")
	validation_count = max(1, round(len(shuffled) * validation))
	validation_count = min(validation_count, len(shuffled) - 1)
	return shuffled[validation_count:], shuffled[:validation_count]


def create_destination(destination: Path) -> None:
	if destination.exists() and any(path.is_file() for path in destination.rglob("*")):
		raise FileExistsError(f"输出目录不为空，为保护已有训练数据拒绝覆盖：{destination}")
	destination.mkdir(parents=True, exist_ok=True)


def prepare_classification(dataset: Path, destination: Path, validation: float, seed: int) -> Path:
	rng = random.Random(seed)
	splits = {}
	for label in ("OK", "NG"):
		source = dataset / "classification" / label
		files = image_files(source) if source.is_dir() else []
		splits[label] = split_files(files, validation, rng)

	create_destination(destination)
	for split in ("train", "val"):
		for label in ("OK", "NG"):
			(destination / split / label).mkdir(parents=True, exist_ok=True)

	for label, (train, val) in splits.items():
		for split, samples in (("train", train), ("val", val)):
			for index, image in enumerate(samples):
				shutil.copy2(image, destination / split / label / f"{label}_{index:06d}{image.suffix.lower()}")

	return destination


def prepare_detection(dataset: Path, destination: Path, validation: float, seed: int) -> Path:
	rng = random.Random(seed)
	images = dataset / "detection" / "images"
	labels = dataset / "detection" / "labels"
	files = image_files(images) if images.is_dir() else []
	if not files:
		raise FileNotFoundError(f"没有找到图像样本：{images}")
	pairs: list[tuple[Path, Path]] = []
	for image in files:
		label = labels / f"{image.stem}.txt"
		if not label.is_file():
			raise FileNotFoundError(f"图像缺少 YOLO 标签文件（OK 图像也需要空文件）：{label}")
		for line_number, line in enumerate(label.read_text(encoding="utf-8").splitlines(), start=1):
			parts = line.split()
			if len(parts) != 5 or parts[0] != "0":
				raise ValueError(f"YOLO 标签格式错误：{label}:{line_number}")
			coordinates = [float(value) for value in parts[1:]]
			if any(not 0 <= value <= 1 for value in coordinates) or coordinates[2] == 0 or coordinates[3] == 0:
				raise ValueError(f"YOLO 边界框坐标必须在 0 到 1 范围内且宽高大于 0：{label}:{line_number}")
		pairs.append((image, label))

	groups = {"OK": [], "NG": []}
	for pair in pairs:
		label_contents = pair[1].read_text(encoding="utf-8").strip()
		groups["NG" if label_contents else "OK"].append(pair)
	train_pairs: list[tuple[Path, Path]] = []
	val_pairs: list[tuple[Path, Path]] = []
	for category, category_pairs in groups.items():
		if len(category_pairs) < 2:
			raise ValueError(f"YOLO 训练/验证需要至少 2 张 {category} 图像：当前 {len(category_pairs)} 张")
		rng.shuffle(category_pairs)
		validation_count = min(max(1, round(len(category_pairs) * validation)), len(category_pairs) - 1)
		val_pairs.extend(category_pairs[:validation_count])
		train_pairs.extend(category_pairs[validation_count:])
	rng.shuffle(train_pairs)
	rng.shuffle(val_pairs)
	create_destination(destination)
	for split, samples in (("train", train_pairs), ("val", val_pairs)):
		image_dir = destination / "images" / split
		label_dir = destination / "labels" / split
		image_dir.mkdir(parents=True, exist_ok=True)
		label_dir.mkdir(parents=True, exist_ok=True)
		for image, label in samples:
			shutil.copy2(image, image_dir / image.name)
			shutil.copy2(label, label_dir / label.name)

	yaml_path = destination / "data.yaml"
	yaml_path.write_text(
		f"path: {destination.resolve().as_posix()}\n"
		"train: images/train\n"
		"val: images/val\n"
		"names:\n  0: defect\n",
		encoding="utf-8",
	)
	return yaml_path


def positive_int(value: str) -> int:
	number = int(value)
	if number < 1:
		raise argparse.ArgumentTypeError("must be greater than zero")
	return number


def main() -> None:
	parser = argparse.ArgumentParser(description="Split OK/NG samples and train Ultralytics YOLO models.")
	commands = parser.add_subparsers(dest="command", required=True)

	for name in ("prepare-classification", "prepare-detection"):
		command = commands.add_parser(name)
		command.add_argument("--dataset", type=Path, required=True, help="EPL workbench dataset directory")
		command.add_argument("--output", type=Path, required=True, help="New/empty prepared dataset directory")
		command.add_argument("--validation", type=float, default=0.2, help="Validation ratio in (0, 0.5]")
		command.add_argument("--seed", type=int, default=42)

	for name in ("train-classification", "train-detection"):
		command = commands.add_parser(name)
		command.add_argument("--data", type=Path, required=True, help="Prepared classification directory or detector data.yaml")
		command.add_argument("--model", default="yolo11n-cls.pt" if name.endswith("classification") else "yolo11n.pt")
		command.add_argument("--epochs", type=positive_int, default=100)
		command.add_argument("--imgsz", type=positive_int, default=224 if name.endswith("classification") else 640)
		command.add_argument("--project", type=Path, default=Path("runs"))
		command.add_argument("--name", default=name.removeprefix("train-"))

	args = parser.parse_args()
	if hasattr(args, "validation") and not 0 < args.validation <= 0.5:
		parser.error("--validation must be greater than 0 and no greater than 0.5")

	if args.command == "prepare-classification":
		output = prepare_classification(args.dataset, args.output, args.validation, args.seed)
		print(f"Prepared YOLO classification dataset: {output.resolve()}")
	elif args.command == "prepare-detection":
		data_yaml = prepare_detection(args.dataset, args.output, args.validation, args.seed)
		print(f"Prepared YOLO detection configuration: {data_yaml.resolve()}")
	else:
		from ultralytics import YOLO

		project = args.project.resolve()
		run_directory = project / args.name
		if run_directory.exists():
			raise FileExistsError(f"训练输出目录已存在，为保护已有模型拒绝覆盖：{run_directory}")
		model = YOLO(args.model)
		model.train(
			data=str(args.data.resolve()),
			epochs=args.epochs,
			imgsz=args.imgsz,
			project=str(project),
			name=args.name,
			exist_ok=False,
		)
		best_checkpoint = run_directory / "weights" / "best.pt"
		if not best_checkpoint.is_file():
			raise FileNotFoundError(f"训练未生成预期的最佳模型文件：{best_checkpoint}")
		print(f"Training finished. Results: {run_directory}")
		print(f"Best checkpoint: {best_checkpoint}")


if __name__ == "__main__":
	main()
