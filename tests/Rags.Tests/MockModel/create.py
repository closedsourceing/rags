"""Makes the mock of an embedding model: python3 create.py (needs the package onnx).

Each word has four fixed numbers. Words with the same meaning have nearly the same ones.
Like a real model, it reads at most 256 word pieces, and fails with more.
"""
import numpy as np
import onnx
from onnx import TensorProto, helper, numpy_helper

WORDS = {
    "[PAD]": (0, 0, 0, 0), "[UNK]": (0, 0, 0, 0), "[CLS]": (0, 0, 0, 0), "[SEP]": (0, 0, 0, 0), "[MASK]": (0, 0, 0, 0),
    "car": (1, 0, 0, 0), "vehicle": (0.9, 0.1, 0, 0),
    "lunch": (0, 1, 0, 0), "cafeteria": (0, 0.9, 0.1, 0),
    "holiday": (0, 0, 1, 0), "vacation": (0, 0, 0.9, 0.1),
    "?": (0, 0, 0, 1),
}

nodes = [
    helper.make_node("Gather", ["words", "input_ids"], ["meaning"]),
    helper.make_node("Shape", ["input_ids"], ["shape"]),
    helper.make_node("Gather", ["shape", "one"], ["length"]),
    helper.make_node("Range", ["zero", "length", "one"], ["places"]),
    helper.make_node("Gather", ["positions", "places"], ["place"]),
    helper.make_node("Add", ["meaning", "place"], ["last_hidden_state"]),
]
graph = helper.make_graph(
    nodes, "mock",
    [helper.make_tensor_value_info(name, TensorProto.INT64, [1, "length"])
     for name in ("input_ids", "attention_mask", "token_type_ids")],
    [helper.make_tensor_value_info("last_hidden_state", TensorProto.FLOAT, [1, "length", 4])],
    [numpy_helper.from_array(np.array(list(WORDS.values()), np.float32), "words"),
     numpy_helper.from_array(np.zeros((256, 4), np.float32), "positions"),
     numpy_helper.from_array(np.array(0, np.int64), "zero"),
     numpy_helper.from_array(np.array(1, np.int64), "one")])
model = helper.make_model(graph, opset_imports=[helper.make_opsetid("", 17)], ir_version=8)
onnx.checker.check_model(model)
onnx.save(model, "model.onnx")
with open("vocab.txt", "w", newline="\n") as file:
    file.write("\n".join(WORDS) + "\n")
